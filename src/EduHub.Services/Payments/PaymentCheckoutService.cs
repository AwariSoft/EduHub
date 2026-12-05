using System.Data.Common;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduHub.Services.Payments;

/// <summary>CheckoutUrl is set only when the order is Pending and must be paid on the hosted Stripe page.</summary>
public sealed record CheckoutStartResult(int? OrderId, OrderStatus? Status, string? CheckoutUrl, string? Error);

public interface IPaymentCheckoutService
{
    /// <summary>Creates the order, then a hosted Checkout Session for it. Zero-total orders are Paid and make no provider call.</summary>
    Task<CheckoutStartResult> StartCheckoutAsync(int studentId, CancellationToken ct = default);
}

public sealed class PaymentCheckoutService(
    ApplicationDbContext db,
    IOrderService orders,
    IPaymentGateway gateway,
    IOptions<StripeOptions> options,
    IClock clock,
    ILogger<PaymentCheckoutService> logger) : IPaymentCheckoutService
{
    public const string UnavailableMessage = "Online payment is unavailable right now. Please try again.";
    private const string ExpiredMessage = "Your checkout expired before payment could start. Please try again.";

    public async Task<CheckoutStartResult> StartCheckoutAsync(int studentId, CancellationToken ct = default)
    {
        // An order whose session outcome is unknown is resumed rather than replaced: the same idempotency key
        // is reused, so Stripe returns the session that may already exist instead of creating a second one.
        var orderId = await FindUnresolvedOrderAsync(studentId, ct);
        if (orderId is null)
        {
            // The order commits before any provider call, so no Stripe request runs inside a database transaction.
            var checkout = await orders.CreateOrderAsync(studentId, ct);
            if (checkout.OrderId is not int created)
                return new CheckoutStartResult(null, null, null, checkout.Error ?? UnavailableMessage);

            // Sessions of Pending orders this checkout expired are closed on Stripe so they cannot be paid.
            foreach (var sessionId in checkout.ReplacedSessionIds ?? [])
                await ExpireSessionBestEffortAsync(sessionId, ct);

            if (checkout.Status == OrderStatus.Paid)
                return new CheckoutStartResult(created, OrderStatus.Paid, null, null);
            orderId = created;
        }

        if (!options.Value.Enabled)
        {
            await ExpireOwnOrderAsync(orderId.Value);
            return Fail(UnavailableMessage);
        }

        var order = await db.Orders.AsNoTracking()
            .Where(o => o.OrderId == orderId)
            .Select(o => new { o.Currency, o.ExpiresAtUtc })
            .SingleAsync(ct);
        var items = await db.OrderItems.AsNoTracking()
            .Where(i => i.OrderId == orderId && i.PricePaid > 0m)
            .OrderBy(i => i.LineNumber)
            .Select(i => new { i.CourseTitle, i.PricePaid })
            .ToListAsync(ct);

        // Stripe needs UTC; SQL Server returns datetime2 with an unspecified kind.
        var expiresAtUtc = DateTime.SpecifyKind(order.ExpiresAtUtc ?? throw new InvalidOperationException("Pending order has no expiry."), DateTimeKind.Utc);
        var baseUrl = options.Value.PublicBaseUrl.TrimEnd('/');
        // Identical parameters on every resume are required for Stripe to accept the reused idempotency key.
        var request = new CheckoutSessionRequest(
            orderId.Value,
            order.Currency,
            expiresAtUtc,
            items.Select(i => new CheckoutSessionLine(i.CourseTitle, CurrencyRules.ToMinorUnits(i.PricePaid, order.Currency))).ToList(),
            SuccessUrl: $"{baseUrl}/checkout/success?order={orderId}",
            CancelUrl: $"{baseUrl}/checkout/cancel?order={orderId}");

        CheckoutSession session;
        try
        {
            session = await gateway.CreateCheckoutSessionAsync(request, ct);
        }
        catch (PaymentGatewayException ex) when (ex.OutcomeUnknown)
        {
            // Stripe may have created a session. The order stays Pending so the next attempt resumes it with the same key,
            // and the open marker keeps it visible for reconciliation. It is not expired, because a paid session would then be orphaned.
            logger.LogWarning(ex, "Stripe checkout session outcome is unknown for order {OrderId}.", orderId);
            await RecordUnknownOutcomeAsync(orderId.Value, null, "Stripe did not confirm whether a checkout session was created.");
            return Fail(UnavailableMessage);
        }
        catch (PaymentGatewayException ex)
        {
            // Stripe definitely created nothing, so the order can be released now.
            logger.LogWarning(ex, "Stripe checkout session could not be created for order {OrderId}.", orderId);
            await ExpireOwnOrderAsync(orderId.Value);
            return Fail(UnavailableMessage);
        }

        try
        {
            // Conditional on Pending: a concurrent checkout may have expired this order while Stripe was being called.
            var saved = await db.Orders
                .Where(o => o.OrderId == orderId && o.Status == OrderStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.StripeSessionId, session.SessionId), ct);
            if (saved == 0)
            {
                await ExpireSessionBestEffortAsync(session.SessionId, ct);
                return Fail(ExpiredMessage);
            }
        }
        catch (DbException ex)
        {
            // Stripe created the session but EduHub could not record it. The session is left to expire on its own;
            // a payment on it is adopted by its order_id metadata in the webhook.
            logger.LogError(ex, "Checkout session {SessionId} was created for order {OrderId} but could not be saved.", session.SessionId, orderId);
            await RecordUnknownOutcomeAsync(orderId.Value, session.SessionId, "Stripe created a checkout session but it could not be saved on the order.");
            return Fail(UnavailableMessage);
        }

        await db.PaymentDiscrepancies
            .Where(d => d.OrderId == orderId && d.Kind == PaymentDiscrepancyKinds.CheckoutOutcomeUnknown && d.ResolvedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.ResolvedAtUtc, (DateTime?)clock.UtcNow), ct);

        return new CheckoutStartResult(orderId, OrderStatus.Pending, session.Url, null);
    }

    /// <summary>The student's Pending order with an unresolved unknown outcome and no session, if it has not expired.</summary>
    private async Task<int?> FindUnresolvedOrderAsync(int studentId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        return await db.Orders.AsNoTracking()
            .Where(o => o.StudentId == studentId
                && o.Status == OrderStatus.Pending
                && o.StripeSessionId == null
                && o.ExpiresAtUtc > now
                && db.PaymentDiscrepancies.Any(d => d.OrderId == o.OrderId
                    && d.Kind == PaymentDiscrepancyKinds.CheckoutOutcomeUnknown
                    && d.ResolvedAtUtc == null))
            .OrderByDescending(o => o.OrderId)
            .Select(o => (int?)o.OrderId)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>Opens one CheckoutOutcomeUnknown marker per order. Uses no cancellation token so the record is kept even when the caller has gone.</summary>
    private async Task RecordUnknownOutcomeAsync(int orderId, string? sessionId, string detail)
    {
        var alreadyOpen = await db.PaymentDiscrepancies.AnyAsync(d =>
            d.OrderId == orderId && d.Kind == PaymentDiscrepancyKinds.CheckoutOutcomeUnknown && d.ResolvedAtUtc == null, CancellationToken.None);
        if (alreadyOpen)
            return;

        db.PaymentDiscrepancies.Add(new PaymentDiscrepancy
        {
            OrderId = orderId,
            Kind = PaymentDiscrepancyKinds.CheckoutOutcomeUnknown,
            StripeObjectId = sessionId,
            Detail = detail,
            DetectedAtUtc = clock.UtcNow,
        });
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Expires a Pending order locally and releases its coupon hold. Uses no cancellation token so cleanup always runs.</summary>
    private async Task ExpireOwnOrderAsync(int orderId) =>
        await PendingOrderExpiry.ExpireAsync(db, db.Orders.Where(o => o.OrderId == orderId), CancellationToken.None);

    /// <summary>Failure to expire a session is logged, not surfaced: the local order is already expired, so the session cannot complete it.</summary>
    private async Task ExpireSessionBestEffortAsync(string sessionId, CancellationToken ct)
    {
        try
        {
            await gateway.ExpireSessionAsync(sessionId, ct);
        }
        catch (PaymentGatewayException ex)
        {
            logger.LogWarning(ex, "Stripe checkout session {SessionId} could not be expired.", sessionId);
        }
    }

    private static CheckoutStartResult Fail(string error) => new(null, null, null, error);
}
