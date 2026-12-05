using System.Diagnostics;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using EduHub.Services.Enrollments;
using EduHub.Services.Events;
using EduHub.Services.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>
/// Slice 5 refund reconciliation against SQL Server with a fake gateway (no Stripe calls): full and partial refunds,
/// ledger allocation, enrolment revocation and reactivation, out-of-order delivery, and the reconciliation worker.
/// Each test seeds its own order, so tests do not depend on each other.
/// </summary>
public class PaymentSlice5Tests(PaymentSchemaFixture fixture) : IClassFixture<PaymentSchemaFixture>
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

        public Task<CheckoutSession> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken ct = default) =>
            Task.FromResult(new CheckoutSession("cs_fake_" + request.OrderId, "https://checkout.test/" + request.OrderId, request.ExpiresAtUtc));

        public Task ExpireSessionAsync(string sessionId, CancellationToken ct = default) => Task.CompletedTask;

        public PaymentProviderEvent VerifyWebhook(string rawBody, string signatureHeader) =>
            NextEvent ?? throw new PaymentWebhookRejectedException("Signature rejected by fake.");

        public Task<ProviderRefund> GetRefundAsync(string refundId, CancellationToken ct = default) =>
            Task.FromResult(Refunds.TryGetValue(refundId, out var refund) ? refund : throw new PaymentGatewayException("Refund not found by fake."));

        public Task<ProviderPaymentIntent> GetPaymentIntentAsync(string paymentIntentId, CancellationToken ct = default) =>
            Task.FromResult(Intents.TryGetValue(paymentIntentId, out var intent) ? intent : throw new PaymentGatewayException("Intent not found by fake."));

        public Dictionary<string, ProviderRefund> Refunds { get; } = new();

        public Dictionary<string, ProviderPaymentIntent> Intents { get; } = new();
    }

    private ApplicationDbContext Db() => fixture.Scratch.CreateContext();

    private static string Session() => "cs_" + CommerceFixtures.Tag();

    private static string Pi() => "pi_" + CommerceFixtures.Tag();

    private static PaymentSettlementService Settlement(ApplicationDbContext db, IPaymentGateway gateway)
    {
        var uow = new UnitOfWork(db);
        var clock = new FixedClock(Start);
        return new PaymentSettlementService(db, uow, clock,
            new EnrollmentService(db, uow, clock, new NoOpEvents()), gateway,
            NullLogger<PaymentSettlementService>.Instance);
    }

    private static PaymentWebhookService Webhooks(ApplicationDbContext db, IPaymentGateway gateway)
    {
        var uow = new UnitOfWork(db);
        var clock = new FixedClock(Start);
        var refunds = new PaymentRefundService(db, uow, clock);
        return new PaymentWebhookService(db, uow, clock, gateway, Settlement(db, gateway), refunds);
    }

    private static PaymentProviderEvent PaidEvent(string sessionId, string pi, long amountMinor = 1000, string currency = "USD") =>
        new($"evt_{CommerceFixtures.Tag()}", "checkout.session.completed", sessionId, pi, amountMinor, currency, true);

    private static PaymentProviderEvent RefundEvent(string pi, long amountMinor, string currency = "USD",
        string status = "succeeded", string? refundId = null, string? eventId = null) =>
        new(eventId ?? $"evt_{CommerceFixtures.Tag()}", "refund.updated", null, pi, amountMinor, currency, false,
            null, refundId ?? "re_" + CommerceFixtures.Tag(), amountMinor, status);

    private async Task<RefundOutcome> RefundAsync(PaymentProviderEvent evt)
    {
        await using var db = Db();
        return await new PaymentRefundService(db, new UnitOfWork(db), new FixedClock(Start)).ApplyAsync(evt);
    }

    /// <summary>Creates a Pending checkout order and fulfils it through the paid webhook path (order Paid, enrolled).</summary>
    private async Task<(int OrderId, string Pi)> PaidOrderAsync(GraphIds g)
    {
        await using var db = Db();
        var session = Session();
        var pi = Pi();
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Pending, session);
        order.ExpiresAtUtc = Start.AddMinutes(20);
        await db.SaveChangesAsync();

        await Settlement(db, new FakePaymentGateway()).FulfilAsync(PaidEvent(session, pi));
        await db.SaveChangesAsync();
        return (order.OrderId, pi);
    }

    /// <summary>A Paid order with two lines (6.00 and 4.00) and reconciled fees (1.20/0.80) and earnings (4.80/3.20).</summary>
    private async Task<(int OrderId, string Pi)> PaidTwoLineOrderAsync(GraphIds g)
    {
        await using var db = Db();
        var pi = Pi();
        var order = new Order
        {
            ReceiptNumber = CommerceFixtures.Tag() + CommerceFixtures.Tag(),
            StudentId = g.StudentId,
            Status = OrderStatus.Paid,
            ListTotal = 10m,
            DiscountTotal = 0m,
            Total = 10m,
            Currency = "USD",
            CommissionPercent = 20m,
            StripePaymentIntentId = pi,
            CreatedAtUtc = Start,
            Items =
            [
                new OrderItem
                {
                    LineNumber = 1, CourseId = g.CourseId, CourseTitle = "Line one", ListPrice = 6m, DiscountApplied = 0m,
                    PricePaid = 6m, InstructorProfileId = g.InstructorId, CommissionPercent = 20m,
                    PlatformFee = 1.2m, InstructorEarning = 4.8m,
                },
                new OrderItem
                {
                    LineNumber = 2, CourseId = g.CourseId, CourseTitle = "Line two", ListPrice = 4m, DiscountApplied = 0m,
                    PricePaid = 4m, InstructorProfileId = g.InstructorId, CommissionPercent = 20m,
                    PlatformFee = 0.8m, InstructorEarning = 3.2m,
                },
            ],
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return (order.OrderId, pi);
    }

    private async Task<Order> ReadOrderAsync(int orderId)
    {
        await using var db = Db();
        return await db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == orderId);
    }

    private async Task<List<OrderRefund>> LedgerAsync(int orderId)
    {
        await using var db = Db();
        return await db.OrderRefunds.AsNoTracking().Include(r => r.ItemRefunds)
            .Where(r => r.OrderId == orderId).ToListAsync();
    }

    private async Task<Enrollment> EnrollmentAsync(int studentId, int courseId)
    {
        await using var db = Db();
        return await db.Enrollments.AsNoTracking()
            .SingleAsync(e => e.StudentId == studentId && e.CourseId == courseId);
    }

    private async Task<List<PaymentDiscrepancy>> DiscrepanciesAsync(int orderId)
    {
        await using var db = Db();
        return await db.PaymentDiscrepancies.AsNoTracking().Where(d => d.OrderId == orderId).ToListAsync();
    }

    // ---- Refund reconciliation ----

    [Fact]
    public async Task Full_refund_marks_order_refunded_writes_ledger_and_revokes_enrolment()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidOrderAsync(g);

        var outcome = await RefundAsync(RefundEvent(pi, 1000));

        Assert.Equal(RefundOutcome.Applied, outcome);
        var order = await ReadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Refunded, order.Status);
        Assert.Equal(10m, order.RefundedTotal);
        Assert.NotNull(order.RefundedAtUtc);

        var ledger = await LedgerAsync(orderId);
        var entry = Assert.Single(ledger);
        Assert.Equal(10m, entry.Amount);
        Assert.Equal(2m, Assert.Single(entry.ItemRefunds).PlatformFeeReversed);

        var enrolment = await EnrollmentAsync(g.StudentId, g.CourseId);
        Assert.Equal(EnrollmentStatus.Revoked, enrolment.Status);
        Assert.NotNull(enrolment.RevokedAtUtc);
        Assert.Equal("Order fully refunded", enrolment.RevokedReason);
    }

    [Fact]
    public async Task Partial_refund_marks_order_partially_refunded_and_keeps_enrolment_active()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidOrderAsync(g);

        var outcome = await RefundAsync(RefundEvent(pi, 400));

        Assert.Equal(RefundOutcome.Applied, outcome);
        var order = await ReadOrderAsync(orderId);
        Assert.Equal(OrderStatus.PartiallyRefunded, order.Status);
        Assert.Equal(4m, order.RefundedTotal);
        Assert.Equal(EnrollmentStatus.Active, (await EnrollmentAsync(g.StudentId, g.CourseId)).Status);
    }

    [Fact]
    public async Task Multiple_partial_refunds_reach_refunded_and_fees_reconcile_to_the_order_item()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidOrderAsync(g);

        Assert.Equal(RefundOutcome.Applied, await RefundAsync(RefundEvent(pi, 300)));
        Assert.Equal(RefundOutcome.Applied, await RefundAsync(RefundEvent(pi, 700)));

        var order = await ReadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Refunded, order.Status);
        Assert.Equal(10m, order.RefundedTotal);

        var ledger = await LedgerAsync(orderId);
        Assert.Equal(2, ledger.Count);
        var items = ledger.SelectMany(r => r.ItemRefunds).ToList();
        Assert.Equal(10m, items.Sum(i => i.Amount));
        Assert.Equal(2.00m, items.Sum(i => i.PlatformFeeReversed));
        Assert.Equal(8.00m, items.Sum(i => i.InstructorEarningReversed));
    }

    [Fact]
    public async Task Redelivery_of_the_same_event_does_not_create_a_second_refund()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidOrderAsync(g);
        var evt = RefundEvent(pi, 300);
        var gateway = new FakePaymentGateway { NextEvent = evt };

        await Webhooks(Db(), gateway).HandleAsync("{}", "sig");
        await Webhooks(Db(), gateway).HandleAsync("{}", "sig");

        var order = await ReadOrderAsync(orderId);
        Assert.Equal(3m, order.RefundedTotal);
        Assert.Single(await LedgerAsync(orderId));
    }

    [Fact]
    public async Task Same_refund_under_a_new_event_id_is_recognised_and_not_applied_twice()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidOrderAsync(g);
        var refundId = "re_" + CommerceFixtures.Tag();

        Assert.Equal(RefundOutcome.Applied, await RefundAsync(RefundEvent(pi, 300, refundId: refundId)));
        Assert.Equal(RefundOutcome.AlreadyApplied, await RefundAsync(RefundEvent(pi, 300, refundId: refundId)));

        Assert.Equal(3m, (await ReadOrderAsync(orderId)).RefundedTotal);
        Assert.Single(await LedgerAsync(orderId));
    }

    [Fact]
    public async Task Refund_arriving_before_payment_is_deferred_then_applied_on_redelivery()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var session = Session();
        var pi = Pi();
        var pending = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Pending, session);
        pending.ExpiresAtUtc = Start.AddMinutes(20);
        await seed.SaveChangesAsync();

        var refund = RefundEvent(pi, 300);
        var refundGateway = new FakePaymentGateway { NextEvent = refund };
        await Assert.ThrowsAsync<PaymentEventDeferredException>(() => Webhooks(Db(), refundGateway).HandleAsync("{}", "sig"));
        Assert.Empty(await LedgerAsync(pending.OrderId));

        var paidGateway = new FakePaymentGateway { NextEvent = PaidEvent(session, pi) };
        await Webhooks(Db(), paidGateway).HandleAsync("{}", "sig");
        Assert.Equal(OrderStatus.Paid, (await ReadOrderAsync(pending.OrderId)).Status);

        await Webhooks(Db(), refundGateway).HandleAsync("{}", "sig");

        var order = await ReadOrderAsync(pending.OrderId);
        Assert.Equal(OrderStatus.PartiallyRefunded, order.Status);
        Assert.Equal(3m, order.RefundedTotal);
        Assert.Single(await LedgerAsync(pending.OrderId));
    }

    [Fact]
    public async Task Refund_over_the_remaining_balance_is_flagged_and_not_recorded()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidOrderAsync(g);

        var outcome = await RefundAsync(RefundEvent(pi, 1100));

        Assert.Equal(RefundOutcome.FlaggedForReview, outcome);
        var order = await ReadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(0m, order.RefundedTotal);
        Assert.Empty(await LedgerAsync(orderId));
        Assert.Contains(await DiscrepanciesAsync(orderId), d => d.Kind == PaymentDiscrepancyKinds.RefundOverBalance);
    }

    [Fact]
    public async Task Refund_in_a_different_currency_is_flagged_and_not_recorded()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidOrderAsync(g);

        var outcome = await RefundAsync(RefundEvent(pi, 300, currency: "EUR"));

        Assert.Equal(RefundOutcome.FlaggedForReview, outcome);
        Assert.Equal(0m, (await ReadOrderAsync(orderId)).RefundedTotal);
        Assert.Empty(await LedgerAsync(orderId));
        Assert.Contains(await DiscrepanciesAsync(orderId), d => d.Kind == PaymentDiscrepancyKinds.RefundCurrencyMismatch);
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("pending")]
    [InlineData("canceled")]
    public async Task Refund_that_has_not_succeeded_is_ignored(string status)
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidOrderAsync(g);

        var outcome = await RefundAsync(RefundEvent(pi, 300, status: status));

        Assert.Equal(RefundOutcome.Ignored, outcome);
        var order = await ReadOrderAsync(orderId);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(0m, order.RefundedTotal);
        Assert.Empty(await LedgerAsync(orderId));
    }

    [Fact]
    public async Task Concurrent_refunds_on_one_order_cannot_exceed_its_total()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidOrderAsync(g);

        var outcomes = await Task.WhenAll(
            RefundAsync(RefundEvent(pi, 600)),
            RefundAsync(RefundEvent(pi, 600)));

        Assert.Equal(1, outcomes.Count(o => o == RefundOutcome.Applied));
        Assert.Equal(1, outcomes.Count(o => o == RefundOutcome.FlaggedForReview));
        Assert.Equal(6m, (await ReadOrderAsync(orderId)).RefundedTotal);
        Assert.Single(await LedgerAsync(orderId));
    }

    [Fact]
    public async Task Allocation_splits_a_partial_refund_across_lines_and_reconciles_fees_and_earnings()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidTwoLineOrderAsync(g);

        Assert.Equal(RefundOutcome.Applied, await RefundAsync(RefundEvent(pi, 500)));
        Assert.Equal(RefundOutcome.Applied, await RefundAsync(RefundEvent(pi, 500)));

        Assert.Equal(OrderStatus.Refunded, (await ReadOrderAsync(orderId)).Status);
        var items = (await LedgerAsync(orderId)).SelectMany(r => r.ItemRefunds).ToList();
        Assert.Equal(4, items.Count);
        Assert.Equal(10m, items.Sum(i => i.Amount));

        foreach (var item in items)
        {
            Assert.Equal(item.Amount, item.PlatformFeeReversed + item.InstructorEarningReversed);
        }

        Assert.Equal(2.00m, items.Sum(i => i.PlatformFeeReversed));
        Assert.Equal(8.00m, items.Sum(i => i.InstructorEarningReversed));
    }

    // ---- Enrolment revocation and reactivation ----

    [Fact]
    public async Task Partial_refund_never_revokes_an_enrolment_but_full_refund_does()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (_, pi) = await PaidOrderAsync(g);

        await RefundAsync(RefundEvent(pi, 500));
        Assert.Equal(EnrollmentStatus.Active, (await EnrollmentAsync(g.StudentId, g.CourseId)).Status);

        await RefundAsync(RefundEvent(pi, 500));
        Assert.Equal(EnrollmentStatus.Revoked, (await EnrollmentAsync(g.StudentId, g.CourseId)).Status);
    }

    [Fact]
    public async Task Repurchase_after_full_refund_restores_the_same_enrolment_row()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (firstOrderId, firstPi) = await PaidOrderAsync(g);
        var originalId = (await EnrollmentAsync(g.StudentId, g.CourseId)).EnrollmentId;
        await RefundAsync(RefundEvent(firstPi, 1000));

        var (secondOrderId, _) = await PaidOrderAsync(g);

        var restored = await EnrollmentAsync(g.StudentId, g.CourseId);
        Assert.Equal(originalId, restored.EnrollmentId);
        Assert.Equal(EnrollmentStatus.Active, restored.Status);
        Assert.Equal(secondOrderId, restored.OrderId);
        Assert.Null(restored.RevokedAtUtc);
        Assert.Null(restored.RevokedReason);
        Assert.NotEqual(firstOrderId, restored.OrderId);
    }

    [Fact]
    public async Task Completed_status_is_preserved_when_a_repurchase_restores_access()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (_, pi) = await PaidOrderAsync(g);
        await using (var db = Db())
        {
            await db.Enrollments.Where(e => e.StudentId == g.StudentId && e.CourseId == g.CourseId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Status, EnrollmentStatus.Completed)
                    .SetProperty(e => e.CompletedAtUtc, (DateTime?)Start));
        }

        await RefundAsync(RefundEvent(pi, 1000));
        Assert.Equal(EnrollmentStatus.Revoked, (await EnrollmentAsync(g.StudentId, g.CourseId)).Status);

        await PaidOrderAsync(g);

        Assert.Equal(EnrollmentStatus.Completed, (await EnrollmentAsync(g.StudentId, g.CourseId)).Status);
    }

    [Fact]
    public async Task Refund_of_an_older_order_after_repurchase_does_not_revoke_the_new_access()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (oldOrderId, oldPi) = await PaidOrderAsync(g);
        await RefundAsync(RefundEvent(oldPi, 1000));
        await PaidOrderAsync(g);

        // The old order is already fully refunded, so a further refund against it must not touch the new enrolment.
        var outcome = await RefundAsync(RefundEvent(oldPi, 100));

        Assert.Equal(RefundOutcome.FlaggedForReview, outcome);
        Assert.Equal(OrderStatus.Refunded, (await ReadOrderAsync(oldOrderId)).Status);
        Assert.Equal(EnrollmentStatus.Active, (await EnrollmentAsync(g.StudentId, g.CourseId)).Status);
    }

    // ---- Deferred refund recovery ----

    private sealed class CapturingLogger : ILogger<PaymentRecoveryService>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    private sealed record Deferred(int OrderId, string Session, string Pi, string RefundId, FakePaymentGateway Gateway);

    private static PaymentRecoveryService Recovery(ApplicationDbContext db, IPaymentGateway gateway, DateTime now, ILogger<PaymentRecoveryService>? logger = null)
    {
        var uow = new UnitOfWork(db);
        var clock = new FixedClock(now);
        return new PaymentRecoveryService(db, uow, clock, gateway, new PaymentRefundService(db, uow, clock),
            logger ?? NullLogger<PaymentRecoveryService>.Instance);
    }

    /// <summary>Seeds a Pending order, then delivers a refund that names its payment intent before the payment has settled.</summary>
    private async Task<Deferred> DeferredRefundAsync(GraphIds g)
    {
        await using var seed = Db();
        var session = Session();
        var pi = Pi();
        var pending = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Pending, session);
        pending.ExpiresAtUtc = Start.AddMinutes(20);
        await seed.SaveChangesAsync();

        var refund = RefundEvent(pi, 300);
        var gateway = new FakePaymentGateway { NextEvent = refund };
        await Assert.ThrowsAsync<PaymentEventDeferredException>(() => Webhooks(Db(), gateway).HandleAsync("{}", "sig"));
        return new Deferred(pending.OrderId, session, pi, refund.RefundId!, gateway);
    }

    private Task SettleAsync(Deferred d) =>
        Webhooks(Db(), new FakePaymentGateway { NextEvent = PaidEvent(d.Session, d.Pi) }).HandleAsync("{}", "sig");

    private async Task<List<PaymentDiscrepancy>> DeferredRowsAsync(string refundId)
    {
        await using var db = Db();
        return await db.PaymentDiscrepancies.AsNoTracking()
            .Where(d => (d.Kind == PaymentDiscrepancyKinds.RefundDeferred || d.Kind == PaymentDiscrepancyKinds.RefundDeferredManualReview)
                && d.StripeObjectId == refundId)
            .ToListAsync();
    }

    [Fact]
    public async Task Deferred_refund_is_recorded_once_and_survives_redelivery()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var d = await DeferredRefundAsync(g);

        Assert.Single(await DeferredRowsAsync(d.RefundId));
        await Assert.ThrowsAsync<PaymentEventDeferredException>(() => Webhooks(Db(), d.Gateway).HandleAsync("{}", "sig"));

        Assert.Null(Assert.Single(await DeferredRowsAsync(d.RefundId)).ResolvedAtUtc);
        Assert.Empty(await LedgerAsync(d.OrderId));
    }

    [Fact]
    public async Task Recovery_applies_a_deferred_refund_once_its_payment_is_settled()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var d = await DeferredRefundAsync(g);
        await SettleAsync(d);
        d.Gateway.Refunds[d.RefundId] = new ProviderRefund(d.RefundId, d.Pi, 300, "USD", "succeeded");

        await using (var first = Db())
        {
            await Recovery(first, d.Gateway, Start).RecoverDeferredRefundsAsync();
        }
        await using (var second = Db())
        {
            Assert.Equal(0, await Recovery(second, d.Gateway, Start).RecoverDeferredRefundsAsync());
        }

        var order = await ReadOrderAsync(d.OrderId);
        Assert.Equal(OrderStatus.PartiallyRefunded, order.Status);
        Assert.Equal(3m, order.RefundedTotal);
        Assert.Single(await LedgerAsync(d.OrderId));
        Assert.All(await DeferredRowsAsync(d.RefundId), r => Assert.NotNull(r.ResolvedAtUtc));
    }

    [Fact]
    public async Task Pending_deferred_refund_stays_open_until_stripe_reports_it_succeeded()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var d = await DeferredRefundAsync(g);
        await SettleAsync(d);

        d.Gateway.Refunds[d.RefundId] = new ProviderRefund(d.RefundId, d.Pi, 300, "USD", "pending");
        await using (var pendingPass = Db())
        {
            await Recovery(pendingPass, d.Gateway, Start).RecoverDeferredRefundsAsync();
        }
        Assert.Null(Assert.Single(await DeferredRowsAsync(d.RefundId)).ResolvedAtUtc);
        Assert.Empty(await LedgerAsync(d.OrderId));

        d.Gateway.Refunds[d.RefundId] = new ProviderRefund(d.RefundId, d.Pi, 300, "USD", "succeeded");
        await using (var settledPass = Db())
        {
            await Recovery(settledPass, d.Gateway, Start).RecoverDeferredRefundsAsync();
        }
        Assert.Single(await LedgerAsync(d.OrderId));
        Assert.All(await DeferredRowsAsync(d.RefundId), r => Assert.NotNull(r.ResolvedAtUtc));
    }

    [Fact]
    public async Task Deferred_refund_open_longer_than_24_hours_moves_to_manual_review_and_is_logged()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var d = await DeferredRefundAsync(g);
        d.Gateway.Refunds[d.RefundId] = new ProviderRefund(d.RefundId, d.Pi, 300, "USD", "pending");

        var young = new CapturingLogger();
        await using (var early = Db())
        {
            await Recovery(early, d.Gateway, Start.AddHours(1), young).RecoverDeferredRefundsAsync();
        }
        Assert.DoesNotContain(young.Entries, e => e.Message.Contains(d.RefundId) && e.Message.Contains("manual review"));
        Assert.Equal(PaymentDiscrepancyKinds.RefundDeferred, Assert.Single(await DeferredRowsAsync(d.RefundId)).Kind);

        var old = new CapturingLogger();
        await using (var late = Db())
        {
            await Recovery(late, d.Gateway, Start.AddHours(25), old).RecoverDeferredRefundsAsync();
        }
        Assert.Contains(old.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains(d.RefundId) && e.Message.Contains("manual review"));
        Assert.DoesNotContain(old.Entries, e => e.Level == LogLevel.Error && e.Message.Contains(d.RefundId));

        // Escalation changes the kind only. The row stays open and is not discarded.
        var row = Assert.Single(await DeferredRowsAsync(d.RefundId));
        Assert.Equal(PaymentDiscrepancyKinds.RefundDeferredManualReview, row.Kind);
        Assert.Null(row.ResolvedAtUtc);
    }

    [Fact]
    public async Task Refund_in_manual_review_is_still_applied_once_its_payment_settles()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var d = await DeferredRefundAsync(g);
        d.Gateway.Refunds[d.RefundId] = new ProviderRefund(d.RefundId, d.Pi, 300, "USD", "pending");
        await using (var escalate = Db())
        {
            await Recovery(escalate, d.Gateway, Start.AddHours(25)).RecoverDeferredRefundsAsync();
        }

        // Stripe keeps the refund pending past the window; the payment then settles and Stripe reports success.
        await SettleAsync(d);
        d.Gateway.Refunds[d.RefundId] = new ProviderRefund(d.RefundId, d.Pi, 300, "USD", "succeeded");
        await using (var recover = Db())
        {
            Assert.Equal(1, await Recovery(recover, d.Gateway, Start.AddHours(26)).RecoverDeferredRefundsAsync());
        }

        Assert.Single(await LedgerAsync(d.OrderId));
        Assert.All(await DeferredRowsAsync(d.RefundId), r => Assert.NotNull(r.ResolvedAtUtc));
    }

    [Fact]
    public async Task Redelivery_does_not_duplicate_a_deferral_that_is_already_in_manual_review()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var d = await DeferredRefundAsync(g);
        d.Gateway.Refunds[d.RefundId] = new ProviderRefund(d.RefundId, d.Pi, 300, "USD", "pending");
        await using (var escalate = Db())
        {
            await Recovery(escalate, d.Gateway, Start.AddHours(25)).RecoverDeferredRefundsAsync();
        }

        await Assert.ThrowsAsync<PaymentEventDeferredException>(() => Webhooks(Db(), d.Gateway).HandleAsync("{}", "sig"));

        Assert.Single(await DeferredRowsAsync(d.RefundId));
    }

    [Fact]
    public async Task Deferred_row_records_payment_intent_and_amount_so_recovery_can_correlate_it()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var d = await DeferredRefundAsync(g);

        var row = Assert.Single(await DeferredRowsAsync(d.RefundId));
        Assert.Equal(PaymentDiscrepancyKinds.RefundDeferred, row.Kind);
        Assert.Contains(d.Pi, row.Detail);
        Assert.Contains("300", row.Detail);
        Assert.Contains("USD", row.Detail);
    }

    // ---- Duplicate payments on settled orders ----

    /// <summary>A Paid order plus a second payment intent recorded as RefundRequired against it.</summary>
    private async Task<(int OrderId, string Pi, int MarkerId)> DuplicatePaymentAsync(GraphIds g)
    {
        var (orderId, _) = await PaidOrderAsync(g);
        var secondPi = Pi();
        await using var db = Db();
        var marker = new PaymentDiscrepancy
        {
            OrderId = orderId,
            Kind = PaymentDiscrepancyKinds.RefundRequired,
            StripeObjectId = secondPi,
            Detail = "Second payment for a settled order.",
            DetectedAtUtc = Start,
        };
        db.PaymentDiscrepancies.Add(marker);
        await db.SaveChangesAsync();
        return (orderId, secondPi, marker.PaymentDiscrepancyId);
    }

    private async Task<PaymentDiscrepancy> MarkerAsync(int markerId)
    {
        await using var db = Db();
        return await db.PaymentDiscrepancies.AsNoTracking().SingleAsync(d => d.PaymentDiscrepancyId == markerId);
    }

    [Fact]
    public async Task Refund_on_a_second_payment_leaves_the_settled_order_and_enrolment_unchanged()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var dup = await DuplicatePaymentAsync(g);

        Assert.Equal(RefundOutcome.DuplicatePaymentRefund, await RefundAsync(RefundEvent(dup.Pi, 1000)));

        var order = await ReadOrderAsync(dup.OrderId);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(0m, order.RefundedTotal);
        Assert.Null(order.RefundedAtUtc);
        Assert.Empty(await LedgerAsync(dup.OrderId));
        Assert.Equal(EnrollmentStatus.Active, (await EnrollmentAsync(g.StudentId, g.CourseId)).Status);
    }

    [Fact]
    public async Task Refund_required_marker_closes_only_when_the_second_payment_is_fully_refunded()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var dup = await DuplicatePaymentAsync(g);
        var gateway = new FakePaymentGateway();

        gateway.Intents[dup.Pi] = new ProviderPaymentIntent(dup.Pi, 1000, 400, "USD");
        await using (var partial = Db())
        {
            await Recovery(partial, gateway, Start).ReconcileRefundRequiredAsync();
        }
        Assert.Null((await MarkerAsync(dup.MarkerId)).ResolvedAtUtc);

        gateway.Intents[dup.Pi] = new ProviderPaymentIntent(dup.Pi, 1000, 1000, "USD");
        await using (var full = Db())
        {
            await Recovery(full, gateway, Start).ReconcileRefundRequiredAsync();
        }
        Assert.NotNull((await MarkerAsync(dup.MarkerId)).ResolvedAtUtc);
    }

    [Fact]
    public async Task Refund_created_event_is_dispatched_and_applied_like_refund_updated()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var (orderId, pi) = await PaidOrderAsync(g);
        var created = RefundEvent(pi, 1000) with { EventType = "refund.created" };

        var outcome = await Webhooks(Db(), new FakePaymentGateway { NextEvent = created }).HandleAsync("{}", "sig");

        Assert.Equal(WebhookOutcome.Processed, outcome);
        Assert.Equal(OrderStatus.Refunded, (await ReadOrderAsync(orderId)).Status);
        Assert.Single(await LedgerAsync(orderId));
    }

    // ---- Reconciliation worker ----

    [Fact]
    public async Task Reconciliation_worker_does_nothing_when_disabled()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var session = Session();
        var order = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Pending, session);
        order.ExpiresAtUtc = Start.AddMinutes(-1);
        await seed.SaveChangesAsync();

        var worker = BuildWorker(enabled: false, out var provider);
        await worker.StartAsync(CancellationToken.None);
        await worker.StopAsync(CancellationToken.None);
        await provider.DisposeAsync();

        Assert.Equal(OrderStatus.Pending, (await ReadOrderAsync(order.OrderId)).Status);
    }

    [Fact]
    public async Task Reconciliation_worker_expires_abandoned_checkouts_and_stops_promptly()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var order = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Pending, Session());
        order.ExpiresAtUtc = Start.AddMinutes(-1);
        await seed.SaveChangesAsync();

        var worker = BuildWorker(enabled: true, out var provider);
        await worker.StartAsync(CancellationToken.None);

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while ((await ReadOrderAsync(order.OrderId)).Status != OrderStatus.Expired && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100);
        }

        var stopwatch = Stopwatch.StartNew();
        await worker.StopAsync(CancellationToken.None);
        stopwatch.Stop();
        await provider.DisposeAsync();

        Assert.Equal(OrderStatus.Expired, (await ReadOrderAsync(order.OrderId)).Status);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), $"StopAsync took {stopwatch.Elapsed}.");
    }

    /// <summary>Builds the worker over a private service provider, so each pass gets a fresh scoped context.</summary>
    private PaymentReconciliationWorker BuildWorker(bool enabled, out ServiceProvider provider)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IClock>(new FixedClock(Start));
        services.AddScoped(_ => Db());
        services.AddScoped<IPaymentGateway>(_ => new FakePaymentGateway());
        services.AddScoped<IPaymentSettlementService>(sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            return Settlement(db, sp.GetRequiredService<IPaymentGateway>());
        });
        provider = services.BuildServiceProvider();

        return new PaymentReconciliationWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new CommerceOptions { ReconciliationEnabled = enabled }),
            NullLogger<PaymentReconciliationWorker>.Instance);
    }
}
