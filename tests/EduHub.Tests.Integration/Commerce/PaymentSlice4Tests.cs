using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using EduHub.Services.Commerce.Pricing;
using EduHub.Services.Enrollments;
using EduHub.Services.Events;
using EduHub.Services.Exceptions;
using EduHub.Services.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>
/// Slice 4 payment flow against SQL Server with a fake gateway (no Stripe calls): settlement, reconciliation,
/// webhook inbox, checkout start and the concurrent Pending race. Each test uses its own student and session IDs.
/// </summary>
public class PaymentSlice4Tests(PaymentSchemaFixture fixture) : IClassFixture<PaymentSchemaFixture>
{
    private static readonly DateTime Start = DateTime.UtcNow;
    private const string BaseUrl = "https://eduhub.test";

    private sealed class FixedClock(DateTime now) : IClock
    {
        public DateTime UtcNow { get; } = now;
    }

    private sealed class NoOpEvents : IEventPublisher
    {
        public Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default) where TEvent : IDomainEvent => Task.CompletedTask;
    }

    private sealed class FakePaymentGateway : IPaymentGateway
    {
        public PaymentProviderEvent? NextEvent { get; set; }
        public Exception? CreateFailure { get; set; }
        public List<string> Expired { get; } = [];
        public List<CheckoutSessionRequest> Created { get; } = [];
        public string? SessionIdOverride { get; set; }

        public Task<CheckoutSession> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken ct = default)
        {
            Created.Add(request);
            if (CreateFailure is not null) throw CreateFailure;
            var id = SessionIdOverride ?? "cs_fake_" + request.OrderId;
            return Task.FromResult(new CheckoutSession(id, "https://checkout.test/" + request.OrderId, request.ExpiresAtUtc));
        }

        public Task ExpireSessionAsync(string sessionId, CancellationToken ct = default)
        {
            Expired.Add(sessionId);
            return Task.CompletedTask;
        }

        public PaymentProviderEvent VerifyWebhook(string rawBody, string signatureHeader) =>
            NextEvent ?? throw new PaymentWebhookRejectedException("Signature rejected by fake.");

        public Task<ProviderRefund> GetRefundAsync(string refundId, CancellationToken ct = default) =>
            Task.FromResult(Refunds.TryGetValue(refundId, out var refund) ? refund : throw new PaymentGatewayException("Refund not found by fake."));

        public Task<ProviderPaymentIntent> GetPaymentIntentAsync(string paymentIntentId, CancellationToken ct = default) =>
            Task.FromResult(Intents.TryGetValue(paymentIntentId, out var intent) ? intent : throw new PaymentGatewayException("Intent not found by fake."));

        public Dictionary<string, ProviderRefund> Refunds { get; } = new();

        public Dictionary<string, ProviderPaymentIntent> Intents { get; } = new();
    }

    /// <summary>Pauses one SaveChanges just before it writes, so a competing commit can land first.</summary>
    private sealed class GateInterceptor : SaveChangesInterceptor
    {
        private readonly SemaphoreSlim _reached = new(0, 1);
        private readonly SemaphoreSlim _release = new(0, 1);
        private int _armed = 1;

        public Task<bool> WaitUntilPausedAsync() => _reached.WaitAsync(TimeSpan.FromSeconds(30));
        public void Resume() => _release.Release();

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _armed, 0) == 1)
            {
                _reached.Release();
                await _release.WaitAsync(cancellationToken);
            }
            return result;
        }
    }

    private ApplicationDbContext Db() => fixture.Scratch.CreateContext();

    private ApplicationDbContext DbWith(IInterceptor interceptor) => fixture.Scratch.CreateContext(o => o.AddInterceptors(interceptor));

    private static string Session() => "cs_" + CommerceFixtures.Tag();

    private static PaymentProviderEvent PaidEvent(string sessionId, long amountMinor = 1000, string currency = "USD") =>
        new($"evt_{CommerceFixtures.Tag()}", "checkout.session.completed", sessionId, "pi_" + CommerceFixtures.Tag(), amountMinor, currency, true);

    private static PaymentSettlementService Settlement(ApplicationDbContext db, IPaymentGateway gateway, DateTime? now = null)
    {
        var uow = new UnitOfWork(db);
        return new PaymentSettlementService(db, uow, new FixedClock(now ?? Start),
            new EnrollmentService(db, uow, new FixedClock(now ?? Start), new NoOpEvents()), gateway,
            NullLogger<PaymentSettlementService>.Instance);
    }

    private static PaymentWebhookService Webhooks(ApplicationDbContext db, IPaymentGateway gateway, DateTime? now = null)
    {
        var uow = new UnitOfWork(db);
        var clock = new FixedClock(now ?? Start);
        var settlement = Settlement(db, gateway, now);
        var refunds = new PaymentRefundService(db, uow, clock);
        return new PaymentWebhookService(db, uow, clock, gateway, settlement, refunds);
    }

    private static OrderService Orders(ApplicationDbContext db, IEnrollmentService? enrollments = null)
    {
        var clock = new FixedClock(Start);
        var options = Options.Create(new CommerceOptions { CommissionPercent = 20m, Currency = "USD" });
        var uow = new UnitOfWork(db);
        var engine = new PricingEngine([new PromotionStrategy(), new CouponStrategy()]);
        var pricer = new CartPricer(db, engine, clock, options);
        return new OrderService(db, uow, clock, pricer, enrollments ?? new EnrollmentService(db, uow, clock, new NoOpEvents()), options);
    }

    private static PaymentCheckoutService Checkout(ApplicationDbContext db, IPaymentGateway gateway, bool enabled = true, OrderService? orders = null) =>
        new(db, orders ?? Orders(db), gateway,
            Options.Create(new StripeOptions
            {
                Enabled = enabled,
                SecretKey = "sk_test_unit",
                WebhookSecret = "whsec_unit",
                PublicBaseUrl = BaseUrl,
            }),
            new FixedClock(Start),
            NullLogger<PaymentCheckoutService>.Instance);

    private static async Task<GraphIds> SeedPublishedAsync(ApplicationDbContext db)
    {
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var course = await db.Courses.IgnoreQueryFilters().SingleAsync(c => c.CourseId == g.CourseId);
        course.Status = CourseStatus.Published;
        await db.SaveChangesAsync();
        return g;
    }

    /// <summary>Adds a Pending order with an expiry and, optionally, a Held coupon reservation, mirroring what OrderService writes.</summary>
    private static async Task<Order> AddPendingAsync(ApplicationDbContext db, GraphIds g, string sessionId, DateTime expiresAt, Coupon? coupon = null)
    {
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Pending, sessionId);
        order.ExpiresAtUtc = expiresAt;
        if (coupon is not null)
        {
            order.CouponCode = coupon.Code;
            db.CouponReservations.Add(new CouponReservation
            {
                CouponId = coupon.CouponId,
                StudentId = g.StudentId,
                OrderId = order.OrderId,
                Status = CouponReservationStatus.Held,
                ExpiresAtUtc = expiresAt,
                CreatedAtUtc = Start,
            });
            coupon.ReservedCount += 1;
        }
        await db.SaveChangesAsync();
        return order;
    }

    private async Task<Order> ReadOrderAsync(int orderId)
    {
        await using var db = Db();
        return await db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == orderId);
    }

    private async Task<Coupon> ReadCouponAsync(int couponId)
    {
        await using var db = Db();
        return await db.Coupons.AsNoTracking().SingleAsync(c => c.CouponId == couponId);
    }

    private async Task<CouponReservationStatus> ReadReservationAsync(int orderId)
    {
        await using var db = Db();
        return await db.CouponReservations.AsNoTracking().Where(r => r.OrderId == orderId).Select(r => r.Status).SingleAsync();
    }

    private async Task<List<PaymentDiscrepancy>> DiscrepanciesAsync(int orderId)
    {
        await using var db = Db();
        return await db.PaymentDiscrepancies.AsNoTracking().Where(d => d.OrderId == orderId).ToListAsync();
    }

    private async Task<bool> EnrolledAsync(int studentId, int courseId)
    {
        await using var db = Db();
        return await db.Enrollments.AsNoTracking().AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId);
    }

    // ---- Settlement ----

    [Fact]
    public async Task Paid_session_fulfils_pending_order_enrols_student_and_consumes_held_coupon()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20), coupon);

        var outcome = await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(session));
        await Db().SaveChangesAsync();

        Assert.Equal(FulfilmentOutcome.Fulfilled, outcome);
        var read = await ReadOrderAsync(order.OrderId);
        Assert.Equal(OrderStatus.Paid, read.Status);
        Assert.StartsWith("pi_", read.StripePaymentIntentId);
        Assert.True(await EnrolledAsync(g.StudentId, g.CourseId));
        Assert.Equal(CouponReservationStatus.Consumed, await ReadReservationAsync(order.OrderId));
        var coupon2 = await ReadCouponAsync(coupon.CouponId);
        Assert.Equal(1, coupon2.UsedCount);
        Assert.Equal(0, coupon2.ReservedCount);
    }

    [Fact]
    public async Task Paid_session_removes_purchased_course_from_cart_and_clears_applied_coupon()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        await AddPendingAsync(seed, g, session, Start.AddMinutes(20), coupon);
        seed.Carts.Add(new Cart
        {
            StudentId = g.StudentId,
            CouponCode = coupon.Code,
            UpdatedAtUtc = Start,
            Items = { new CartItem { CourseId = g.CourseId, AddedAtUtc = Start } },
        });
        await seed.SaveChangesAsync();

        var outcome = await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(session));

        Assert.Equal(FulfilmentOutcome.Fulfilled, outcome);
        await using var read = Db();
        var cart = await read.Carts.AsNoTracking().Include(c => c.Items).SingleAsync(c => c.StudentId == g.StudentId);
        Assert.Empty(cart.Items);
        Assert.Null(cart.CouponCode);
    }

    [Fact]
    public async Task Amount_mismatch_is_flagged_and_order_stays_pending()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20));

        var outcome = await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(session, amountMinor: 999));
        await Db().SaveChangesAsync();

        Assert.Equal(FulfilmentOutcome.FlaggedForReview, outcome);
        Assert.Equal(OrderStatus.Pending, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.Contains(await DiscrepanciesAsync(order.OrderId), d => d.Kind == PaymentDiscrepancyKinds.AmountMismatch);
        Assert.False(await EnrolledAsync(g.StudentId, g.CourseId));
    }

    [Fact]
    public async Task Currency_mismatch_is_flagged_and_order_stays_pending()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20));

        await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(session, currency: "EUR"));
        await Db().SaveChangesAsync();

        Assert.Equal(OrderStatus.Pending, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.Contains(await DiscrepanciesAsync(order.OrderId), d => d.Kind == PaymentDiscrepancyKinds.CurrencyMismatch);
    }

    [Fact]
    public async Task Paid_event_for_unknown_session_is_recorded_not_dropped()
    {
        var session = "cs_unknown_" + CommerceFixtures.Tag();
        await using var db = Db();
        var outcome = await Settlement(db, new FakePaymentGateway()).FulfilAsync(PaidEvent(session));
        await db.SaveChangesAsync();

        Assert.Equal(FulfilmentOutcome.FlaggedForReview, outcome);
        await using var read = Db();
        Assert.Contains(await read.PaymentDiscrepancies.AsNoTracking().ToListAsync(), d => d.Kind == PaymentDiscrepancyKinds.UnknownSession && d.StripeObjectId == session);
    }

    [Fact]
    public async Task Late_payment_after_expiry_is_fulfilled_and_reconsumes_coupon_when_room_remains()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(-1), coupon);
        // Reconciliation expires the order first, releasing the hold.
        await Settlement(Db(), new FakePaymentGateway()).ReleaseExpiredReservationsAsync(Start);

        var outcome = await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(session));
        await Db().SaveChangesAsync();

        Assert.Equal(FulfilmentOutcome.FulfilledAfterExpiry, outcome);
        Assert.Equal(OrderStatus.Paid, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.True(await EnrolledAsync(g.StudentId, g.CourseId));
        var after = await ReadCouponAsync(coupon.CouponId);
        Assert.Equal(1, after.UsedCount);
        Assert.Equal(0, after.ReservedCount);
        Assert.Empty(await DiscrepanciesAsync(order.OrderId));
    }

    [Fact]
    public async Task Late_payment_with_coupon_exhausted_is_honoured_and_flagged_over_limit()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 1);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(-1), coupon);
        await Settlement(Db(), new FakePaymentGateway()).ReleaseExpiredReservationsAsync(Start);

        // Another student takes the single remaining use while this order is expired.
        await using (var other = Db())
        {
            var c = await other.Coupons.SingleAsync(x => x.CouponId == coupon.CouponId);
            c.UsedCount = 1;
            await other.SaveChangesAsync();
        }

        await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(session));
        await Db().SaveChangesAsync();

        Assert.Equal(OrderStatus.Paid, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.True(await EnrolledAsync(g.StudentId, g.CourseId));
        Assert.Contains(await DiscrepanciesAsync(order.OrderId), d => d.Kind == PaymentDiscrepancyKinds.CouponOverLimit);
        Assert.Equal(1, (await ReadCouponAsync(coupon.CouponId)).UsedCount);
    }

    [Fact]
    public async Task Second_paid_event_for_settled_order_changes_nothing()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20), coupon);
        var evt = PaidEvent(session);

        await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(evt);
        await Db().SaveChangesAsync();
        var second = await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(evt);
        await Db().SaveChangesAsync();

        Assert.Equal(FulfilmentOutcome.AlreadyProcessed, second);
        Assert.Equal(1, (await ReadCouponAsync(coupon.CouponId)).UsedCount);
        Assert.Equal(OrderStatus.Paid, (await ReadOrderAsync(order.OrderId)).Status);
    }

    [Fact]
    public async Task Reconciliation_expires_overdue_orders_releases_holds_and_expires_sessions_on_stripe()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(-1), coupon);
        var reservedBefore = (await ReadCouponAsync(coupon.CouponId)).ReservedCount;

        var gateway = new FakePaymentGateway();
        await Settlement(Db(), gateway).ReleaseExpiredReservationsAsync(Start);

        Assert.Equal(OrderStatus.Expired, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.Equal(CouponReservationStatus.Released, await ReadReservationAsync(order.OrderId));
        Assert.Equal(reservedBefore - 1, (await ReadCouponAsync(coupon.CouponId)).ReservedCount);
        Assert.Contains(session, gateway.Expired);
    }

    [Fact]
    public async Task Reconciliation_leaves_orders_inside_their_window_alone()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20));

        var gateway = new FakePaymentGateway();
        await Settlement(Db(), gateway).ReleaseExpiredReservationsAsync(Start);

        Assert.Equal(OrderStatus.Pending, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.DoesNotContain(session, gateway.Expired);
    }

    [Fact]
    public async Task Over_limit_redemptions_are_flagged_once_per_order_and_usage_stays_at_limit()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 1);
        var sessionA = Session();
        var a = await AddPendingAsync(seed, g, sessionA, Start.AddMinutes(-1), coupon);
        await Settlement(Db(), new FakePaymentGateway()).ReleaseExpiredReservationsAsync(Start);

        // A second expired order for the same coupon, created in a fresh context so tracked counts match the database.
        var sessionB = Session();
        Order b;
        await using (var second = Db())
        {
            var coupon2 = await second.Coupons.SingleAsync(c => c.CouponId == coupon.CouponId);
            b = await AddPendingAsync(second, g, sessionB, Start.AddMinutes(-1), coupon2);
        }
        await Settlement(Db(), new FakePaymentGateway()).ReleaseExpiredReservationsAsync(Start);

        // Another student takes the single use while both orders are expired.
        await using (var other = Db())
        {
            var c = await other.Coupons.SingleAsync(x => x.CouponId == coupon.CouponId);
            c.UsedCount = 1;
            await other.SaveChangesAsync();
        }

        await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(sessionA));
        await Db().SaveChangesAsync();
        await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(sessionB));
        await Db().SaveChangesAsync();
        // A replayed completion for the first order is already processed and must not add a second record.
        await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(sessionA));
        await Db().SaveChangesAsync();

        foreach (var id in new[] { a.OrderId, b.OrderId })
        {
            Assert.Equal(OrderStatus.Paid, (await ReadOrderAsync(id)).Status);
            Assert.Equal(1, (await DiscrepanciesAsync(id)).Count(d => d.Kind == PaymentDiscrepancyKinds.CouponOverLimit));
        }
        var after = await ReadCouponAsync(coupon.CouponId);
        Assert.Equal(1, after.UsedCount);
        Assert.Equal(0, after.ReservedCount);
    }

    [Fact]
    public async Task Paid_session_for_order_never_saved_is_adopted_by_order_id()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var order = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Pending);
        var session = Session();

        var outcome = await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(session) with { OrderId = order.OrderId });
        await Db().SaveChangesAsync();

        Assert.Equal(FulfilmentOutcome.Fulfilled, outcome);
        var read = await ReadOrderAsync(order.OrderId);
        Assert.Equal(OrderStatus.Paid, read.Status);
        Assert.Equal(session, read.StripeSessionId);
        Assert.True(await EnrolledAsync(g.StudentId, g.CourseId));
    }

    [Fact]
    public async Task Paid_session_for_expired_unsaved_order_is_adopted_and_fulfilled_after_expiry()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var order = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Expired);
        var session = Session();

        var outcome = await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(session) with { OrderId = order.OrderId });
        await Db().SaveChangesAsync();

        Assert.Equal(FulfilmentOutcome.FulfilledAfterExpiry, outcome);
        var read = await ReadOrderAsync(order.OrderId);
        Assert.Equal(OrderStatus.Paid, read.Status);
        Assert.Equal(session, read.StripeSessionId);
    }

    [Fact]
    public async Task Paid_session_naming_order_bound_to_another_session_is_flagged_for_refund_review()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var order = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Pending, "cs_other_" + CommerceFixtures.Tag());
        var bound = order.StripeSessionId;

        var outcome = await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(Session()) with { OrderId = order.OrderId });
        await Db().SaveChangesAsync();

        Assert.Equal(FulfilmentOutcome.FlaggedForReview, outcome);
        var read = await ReadOrderAsync(order.OrderId);
        Assert.Equal(OrderStatus.Pending, read.Status);
        Assert.Equal(bound, read.StripeSessionId);
        Assert.Contains(await DiscrepanciesAsync(order.OrderId), d => d.Kind == PaymentDiscrepancyKinds.RefundRequired);
    }

    [Fact]
    public async Task Fulfilment_resolves_open_checkout_outcome_marker_for_the_order()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20));
        seed.PaymentDiscrepancies.Add(new PaymentDiscrepancy
        {
            OrderId = order.OrderId,
            Kind = PaymentDiscrepancyKinds.CheckoutOutcomeUnknown,
            Detail = "Test marker.",
            DetectedAtUtc = Start,
        });
        await seed.SaveChangesAsync();

        await Settlement(Db(), new FakePaymentGateway()).FulfilAsync(PaidEvent(session));
        await Db().SaveChangesAsync();

        var marker = Assert.Single((await DiscrepanciesAsync(order.OrderId)), d => d.Kind == PaymentDiscrepancyKinds.CheckoutOutcomeUnknown);
        Assert.NotNull(marker.ResolvedAtUtc);
    }

    // ---- Webhook inbox ----

    [Fact]
    public async Task Webhook_applies_paid_event_and_records_processed_inbox_row()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20));
        var evt = PaidEvent(session);
        var gateway = new FakePaymentGateway { NextEvent = evt };

        var outcome = await Webhooks(Db(), gateway).HandleAsync("{}", "sig");

        Assert.Equal(WebhookOutcome.Processed, outcome);
        Assert.Equal(OrderStatus.Paid, (await ReadOrderAsync(order.OrderId)).Status);
        await using var read = Db();
        var inbox = await read.StripeEvents.AsNoTracking().SingleAsync(e => e.EventId == evt.EventId);
        Assert.NotNull(inbox.ProcessedAtUtc);
    }

    [Fact]
    public async Task Duplicate_delivery_of_processed_event_is_acknowledged_without_reapplying()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        await AddPendingAsync(seed, g, session, Start.AddMinutes(20), coupon);
        var gateway = new FakePaymentGateway { NextEvent = PaidEvent(session) };

        await Webhooks(Db(), gateway).HandleAsync("{}", "sig");
        var again = await Webhooks(Db(), gateway).HandleAsync("{}", "sig");

        Assert.Equal(WebhookOutcome.Duplicate, again);
        Assert.Equal(1, (await ReadCouponAsync(coupon.CouponId)).UsedCount);
    }

    [Fact]
    public async Task Delivery_while_first_attempt_is_unprocessed_returns_in_progress()
    {
        var evt = PaidEvent(Session());
        await using (var seed = Db())
        {
            seed.StripeEvents.Add(new StripeEvent { EventId = evt.EventId, EventType = evt.EventType, ReceivedAtUtc = Start, Attempts = 1 });
            await seed.SaveChangesAsync();
        }

        var outcome = await Webhooks(Db(), new FakePaymentGateway { NextEvent = evt }).HandleAsync("{}", "sig");

        Assert.Equal(WebhookOutcome.InProgress, outcome);
    }

    [Fact]
    public async Task Rejected_signature_is_refused_before_any_row_is_written()
    {
        var gateway = new FakePaymentGateway { NextEvent = null };

        await Assert.ThrowsAsync<PaymentWebhookRejectedException>(() => Webhooks(Db(), gateway).HandleAsync("{}", "bad"));

        await using var read = Db();
        Assert.False(await read.StripeEvents.AnyAsync(e => e.EventType == "checkout.session.completed" && e.ProcessedAtUtc == null && e.ReceivedAtUtc == Start));
    }

    [Fact]
    public async Task Expired_session_event_expires_pending_order_and_releases_hold()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20), coupon);
        var evt = new PaymentProviderEvent($"evt_{CommerceFixtures.Tag()}", "checkout.session.expired", session, null, null, null, false);

        await Webhooks(Db(), new FakePaymentGateway { NextEvent = evt }).HandleAsync("{}", "sig");

        Assert.Equal(OrderStatus.Expired, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.Equal(0, (await ReadCouponAsync(coupon.CouponId)).ReservedCount);
    }

    // ---- Async payment failure ----

    private static PaymentProviderEvent FailedEvent(string sessionId, int? orderId = null) =>
        new($"evt_{CommerceFixtures.Tag()}", "checkout.session.async_payment_failed", sessionId, null, null, null, false, OrderId: orderId);

    [Fact]
    public async Task Async_payment_failed_expires_pending_order_and_releases_only_its_hold()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        var failing = await AddPendingAsync(seed, g, session, Start.AddMinutes(20), coupon);
        var otherGraph = await SeedPublishedAsync(seed); // one Pending order per student (UX_Order_Student_Pending)
        var other = await AddPendingAsync(seed, otherGraph, Session(), Start.AddMinutes(20), coupon);

        var outcome = await Webhooks(Db(), new FakePaymentGateway { NextEvent = FailedEvent(session, failing.OrderId) })
            .HandleAsync("{}", "sig");

        Assert.Equal(WebhookOutcome.Processed, outcome);
        Assert.Equal(OrderStatus.Expired, (await ReadOrderAsync(failing.OrderId)).Status);
        Assert.Equal(CouponReservationStatus.Released, await ReadReservationAsync(failing.OrderId));
        Assert.Equal(OrderStatus.Pending, (await ReadOrderAsync(other.OrderId)).Status);
        Assert.Equal(CouponReservationStatus.Held, await ReadReservationAsync(other.OrderId));
        Assert.Equal(1, (await ReadCouponAsync(coupon.CouponId)).ReservedCount);
    }

    [Fact]
    public async Task Duplicate_async_payment_failed_delivery_releases_hold_once()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20), coupon);
        var gateway = new FakePaymentGateway { NextEvent = FailedEvent(session, order.OrderId) };

        await Webhooks(Db(), gateway).HandleAsync("{}", "sig");
        var again = await Webhooks(Db(), gateway).HandleAsync("{}", "sig");

        Assert.Equal(WebhookOutcome.Duplicate, again);
        Assert.Equal(0, (await ReadCouponAsync(coupon.CouponId)).ReservedCount);
        Assert.Equal(OrderStatus.Expired, (await ReadOrderAsync(order.OrderId)).Status);
    }

    [Fact]
    public async Task Async_payment_failed_for_unknown_session_changes_nothing()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var order = await AddPendingAsync(seed, g, Session(), Start.AddMinutes(20), coupon);

        var outcome = await Webhooks(Db(), new FakePaymentGateway { NextEvent = FailedEvent(Session()) }).HandleAsync("{}", "sig");

        Assert.Equal(WebhookOutcome.Processed, outcome);
        Assert.Equal(OrderStatus.Pending, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.Equal(CouponReservationStatus.Held, await ReadReservationAsync(order.OrderId));
        Assert.Equal(1, (await ReadCouponAsync(coupon.CouponId)).ReservedCount);
        Assert.Empty(await DiscrepanciesAsync(order.OrderId));
    }

    [Theory]
    [InlineData(OrderStatus.Paid)]
    [InlineData(OrderStatus.PartiallyRefunded)]
    [InlineData(OrderStatus.Refunded)]
    public async Task Async_payment_failed_never_downgrades_a_settled_order(OrderStatus settled)
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var session = Session();
        var order = await CommerceFixtures.AddOrderAsync(seed, g, settled, session);
        if (settled != OrderStatus.Paid)
        {
            order.RefundedTotal = settled == OrderStatus.Refunded ? order.Total : 1m;
            order.RefundedAtUtc = Start;
            await seed.SaveChangesAsync();
        }

        await Webhooks(Db(), new FakePaymentGateway { NextEvent = FailedEvent(session, order.OrderId) }).HandleAsync("{}", "sig");

        Assert.Equal(settled, (await ReadOrderAsync(order.OrderId)).Status);
    }

    [Fact]
    public async Task Async_payment_failed_after_success_changes_nothing()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20), coupon);

        await Webhooks(Db(), new FakePaymentGateway { NextEvent = PaidEvent(session) }).HandleAsync("{}", "sig");
        await Webhooks(Db(), new FakePaymentGateway { NextEvent = FailedEvent(session, order.OrderId) }).HandleAsync("{}", "sig");

        Assert.Equal(OrderStatus.Paid, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.Equal(CouponReservationStatus.Consumed, await ReadReservationAsync(order.OrderId));
        Assert.Equal(1, (await ReadCouponAsync(coupon.CouponId)).UsedCount);
        Assert.True(await EnrolledAsync(g.StudentId, g.CourseId));
    }

    [Fact]
    public async Task Success_after_async_failure_fulfils_from_expired_and_reconsumes_coupon()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20), coupon);

        await Webhooks(Db(), new FakePaymentGateway { NextEvent = FailedEvent(session, order.OrderId) }).HandleAsync("{}", "sig");
        var outcome = await Webhooks(Db(), new FakePaymentGateway { NextEvent = PaidEvent(session) }).HandleAsync("{}", "sig");

        Assert.Equal(WebhookOutcome.Processed, outcome);
        Assert.Equal(OrderStatus.Paid, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.Equal(CouponReservationStatus.Consumed, await ReadReservationAsync(order.OrderId));
        var c = await ReadCouponAsync(coupon.CouponId);
        Assert.Equal(1, c.UsedCount);
        Assert.Equal(0, c.ReservedCount);
        Assert.True(await EnrolledAsync(g.StudentId, g.CourseId));
    }

    [Fact]
    public async Task Async_payment_failed_with_mismatched_order_metadata_releases_nothing()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        var session = Session();
        var order = await AddPendingAsync(seed, g, session, Start.AddMinutes(20), coupon);
        var otherGraph = await SeedPublishedAsync(seed); // one Pending order per student (UX_Order_Student_Pending)
        var otherOrder = await AddPendingAsync(seed, otherGraph, Session(), Start.AddMinutes(20), coupon);

        await Webhooks(Db(), new FakePaymentGateway { NextEvent = FailedEvent(session, otherOrder.OrderId) }).HandleAsync("{}", "sig");

        Assert.Equal(OrderStatus.Pending, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.Equal(CouponReservationStatus.Held, await ReadReservationAsync(order.OrderId));
        Assert.Equal(OrderStatus.Pending, (await ReadOrderAsync(otherOrder.OrderId)).Status);
        Assert.Equal(CouponReservationStatus.Held, await ReadReservationAsync(otherOrder.OrderId));
        Assert.Equal(2, (await ReadCouponAsync(coupon.CouponId)).ReservedCount);
        Assert.Single(await DiscrepanciesAsync(order.OrderId), d => d.Kind == PaymentDiscrepancyKinds.SessionMismatch);
    }

    // ---- Checkout start ----

    [Fact]
    public async Task Checkout_creates_pending_order_with_session_and_returns_hosted_url()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        seed.Carts.Add(new Cart { StudentId = g.StudentId, UpdatedAtUtc = Start, Items = { new CartItem { CourseId = g.CourseId, AddedAtUtc = Start } } });
        await seed.SaveChangesAsync();
        var gateway = new FakePaymentGateway();

        var result = await Checkout(Db(), gateway).StartCheckoutAsync(g.StudentId);

        Assert.Null(result.Error);
        Assert.Equal(OrderStatus.Pending, result.Status);
        Assert.Equal($"https://checkout.test/{result.OrderId}", result.CheckoutUrl);
        var request = Assert.Single(gateway.Created);
        Assert.Equal($"{BaseUrl}/checkout/success?order={result.OrderId}", request.SuccessUrl);
        Assert.Equal(1000L, request.Lines.Single().AmountMinor);
        var read = await ReadOrderAsync(result.OrderId!.Value);
        Assert.Equal($"cs_fake_{result.OrderId}", read.StripeSessionId);
    }

    [Fact]
    public async Task Gateway_failure_expires_own_order_and_surfaces_unavailable()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        seed.Carts.Add(new Cart { StudentId = g.StudentId, UpdatedAtUtc = Start, Items = { new CartItem { CourseId = g.CourseId, AddedAtUtc = Start } } });
        await seed.SaveChangesAsync();
        var gateway = new FakePaymentGateway { CreateFailure = new PaymentGatewayException("Stripe unavailable.") };

        var result = await Checkout(Db(), gateway).StartCheckoutAsync(g.StudentId);

        Assert.Equal(PaymentCheckoutService.UnavailableMessage, result.Error);
        await using var read = Db();
        var order = await read.Orders.AsNoTracking().SingleAsync(o => o.StudentId == g.StudentId);
        Assert.Equal(OrderStatus.Expired, order.Status);
    }

    [Fact]
    public async Task Checkout_with_payments_disabled_creates_no_session_and_expires_order()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        seed.Carts.Add(new Cart { StudentId = g.StudentId, UpdatedAtUtc = Start, Items = { new CartItem { CourseId = g.CourseId, AddedAtUtc = Start } } });
        await seed.SaveChangesAsync();
        var gateway = new FakePaymentGateway();

        var result = await Checkout(Db(), gateway, enabled: false).StartCheckoutAsync(g.StudentId);

        Assert.Equal(PaymentCheckoutService.UnavailableMessage, result.Error);
        Assert.Empty(gateway.Created);
        await using var read = Db();
        Assert.Equal(OrderStatus.Expired, (await read.Orders.AsNoTracking().SingleAsync(o => o.StudentId == g.StudentId)).Status);
    }

    [Fact]
    public async Task Unknown_create_outcome_keeps_order_pending_and_resumes_with_same_key_on_retry()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        seed.Carts.Add(new Cart { StudentId = g.StudentId, UpdatedAtUtc = Start, Items = { new CartItem { CourseId = g.CourseId, AddedAtUtc = Start } } });
        await seed.SaveChangesAsync();
        var gateway = new FakePaymentGateway { CreateFailure = new PaymentGatewayException("Timed out.", null, outcomeUnknown: true) };

        var first = await Checkout(Db(), gateway).StartCheckoutAsync(g.StudentId);

        Assert.Equal(PaymentCheckoutService.UnavailableMessage, first.Error);
        await using (var check = Db())
        {
            var order = await check.Orders.AsNoTracking().SingleAsync(o => o.StudentId == g.StudentId);
            Assert.Equal(OrderStatus.Pending, order.Status);
            Assert.Null(order.StripeSessionId);
        }
        var orderId = (await ReadOrderByStudentAsync(g.StudentId)).OrderId;
        var marker = Assert.Single((await DiscrepanciesAsync(orderId)), d => d.Kind == PaymentDiscrepancyKinds.CheckoutOutcomeUnknown);
        Assert.Null(marker.ResolvedAtUtc);

        // Retry: the same order is resumed with identical parameters, so Stripe's idempotency key matches.
        gateway.CreateFailure = null;
        var second = await Checkout(Db(), gateway).StartCheckoutAsync(g.StudentId);

        Assert.Null(second.Error);
        Assert.Equal(orderId, second.OrderId);
        Assert.Equal(2, gateway.Created.Count);
        Assert.All(gateway.Created, r => Assert.Equal(orderId, r.OrderId));
        Assert.Equal($"cs_fake_{orderId}", (await ReadOrderAsync(orderId)).StripeSessionId);
        var resolved = Assert.Single((await DiscrepanciesAsync(orderId)), d => d.Kind == PaymentDiscrepancyKinds.CheckoutOutcomeUnknown);
        Assert.NotNull(resolved.ResolvedAtUtc);
    }

    [Fact]
    public async Task Old_unknown_marker_still_resumes_the_same_order_while_its_window_is_open()
    {
        // The 24-hour shortcut is removed: a marker's age does not matter, only the 31-minute order window does.
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        seed.Carts.Add(new Cart { StudentId = g.StudentId, UpdatedAtUtc = Start, Items = { new CartItem { CourseId = g.CourseId, AddedAtUtc = Start } } });
        var pending = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Pending);
        pending.StudentId = g.StudentId;
        pending.ExpiresAtUtc = Start.AddMinutes(20);
        seed.PaymentDiscrepancies.Add(new PaymentDiscrepancy
        {
            OrderId = pending.OrderId,
            Kind = PaymentDiscrepancyKinds.CheckoutOutcomeUnknown,
            Detail = "Old unknown outcome.",
            DetectedAtUtc = Start.AddHours(-25),
        });
        await seed.SaveChangesAsync();
        var gateway = new FakePaymentGateway();

        var result = await Checkout(Db(), gateway).StartCheckoutAsync(g.StudentId);

        Assert.Null(result.Error);
        Assert.Equal(pending.OrderId, result.OrderId);
        Assert.All(gateway.Created, r => Assert.Equal(pending.OrderId, r.OrderId));
    }

    [Fact]
    public async Task Unknown_marker_does_not_resume_an_order_whose_window_has_closed()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        seed.Carts.Add(new Cart { StudentId = g.StudentId, UpdatedAtUtc = Start, Items = { new CartItem { CourseId = g.CourseId, AddedAtUtc = Start } } });
        var expired = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Pending);
        expired.StudentId = g.StudentId;
        expired.ExpiresAtUtc = Start.AddMinutes(-1);
        seed.PaymentDiscrepancies.Add(new PaymentDiscrepancy
        {
            OrderId = expired.OrderId,
            Kind = PaymentDiscrepancyKinds.CheckoutOutcomeUnknown,
            Detail = "Unknown outcome, window closed.",
            DetectedAtUtc = Start.AddMinutes(-30),
        });
        await seed.SaveChangesAsync();

        var result = await Checkout(Db(), new FakePaymentGateway()).StartCheckoutAsync(g.StudentId);

        Assert.NotEqual(expired.OrderId, result.OrderId);
    }

    [Fact]
    public async Task Session_created_but_not_saved_records_marker_and_leaves_order_pending()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var other = await SeedPublishedAsync(seed);
        // Another order already owns the session id Stripe returns, so saving it on this order violates UX_Order_StripeSessionId.
        var taken = "cs_taken_" + CommerceFixtures.Tag();
        await CommerceFixtures.AddOrderAsync(seed, other, OrderStatus.Paid, taken);
        seed.Carts.Add(new Cart { StudentId = g.StudentId, UpdatedAtUtc = Start, Items = { new CartItem { CourseId = g.CourseId, AddedAtUtc = Start } } });
        await seed.SaveChangesAsync();

        var result = await Checkout(Db(), new FakePaymentGateway { SessionIdOverride = taken }).StartCheckoutAsync(g.StudentId);

        Assert.Equal(PaymentCheckoutService.UnavailableMessage, result.Error);
        var order = await ReadOrderByStudentAsync(g.StudentId);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Null(order.StripeSessionId);
        var marker = Assert.Single((await DiscrepanciesAsync(order.OrderId)), d => d.Kind == PaymentDiscrepancyKinds.CheckoutOutcomeUnknown);
        Assert.Equal(taken, marker.StripeObjectId);
        Assert.Null(marker.ResolvedAtUtc);
    }

    // ---- Concurrency ----

    [Fact]
    public async Task Checkout_racing_a_pending_order_for_the_same_student_gets_conflict_and_leaves_no_trace()
    {
        await using var seed = Db();
        var g = await SeedPublishedAsync(seed);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5);
        seed.Carts.Add(new Cart
        {
            StudentId = g.StudentId,
            UpdatedAtUtc = Start,
            CouponCode = coupon.Code,
            Items = { new CartItem { CourseId = g.CourseId, AddedAtUtc = Start } },
        });
        await seed.SaveChangesAsync();
        var gate = new GateInterceptor();
        var gateway = new FakePaymentGateway();

        // The racing checkout takes its coupon hold and then pauses just before its Order INSERT.
        var racing = Checkout(DbWith(gate), gateway).StartCheckoutAsync(g.StudentId);
        Assert.True(await gate.WaitUntilPausedAsync());

        // A competing checkout for the same student commits its Pending order first. This is deterministic, not timing-based.
        await using (var competitor = Db())
        {
            await AddPendingAsync(competitor, g, Session(), Start.AddMinutes(20));
        }
        gate.Resume();

        await Assert.ThrowsAsync<ConflictException>(() => racing);

        Assert.Empty(gateway.Created);
        await using var read = Db();
        Assert.Equal(1, await read.Orders.AsNoTracking().CountAsync(o => o.StudentId == g.StudentId && o.Status == OrderStatus.Pending));
        var after = await read.Coupons.AsNoTracking().SingleAsync(c => c.CouponId == coupon.CouponId);
        Assert.Equal(0, after.ReservedCount);
        Assert.Equal(0, after.UsedCount);
    }

    private async Task<Order> ReadOrderByStudentAsync(int studentId)
    {
        await using var db = Db();
        return await db.Orders.AsNoTracking().SingleAsync(o => o.StudentId == studentId);
    }
}
