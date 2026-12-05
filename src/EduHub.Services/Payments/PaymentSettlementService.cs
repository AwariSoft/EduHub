using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using EduHub.Services.Enrollments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduHub.Services.Payments;

public enum FulfilmentOutcome
{
    Fulfilled,
    /// <summary>The order had expired before payment arrived; it was fulfilled anyway and any coupon issue was flagged.</summary>
    FulfilledAfterExpiry,
    /// <summary>The order was already settled by an earlier event, so nothing changed.</summary>
    AlreadyProcessed,
    /// <summary>The event was not a completed payment, so nothing was fulfilled.</summary>
    NotPaid,
    /// <summary>The payment could not be fulfilled as-is and was recorded as a PaymentDiscrepancy for review.</summary>
    FlaggedForReview,
}

/// <summary>Values of PaymentDiscrepancy.Kind. The column has no check constraint, so new kinds need no migration.</summary>
public static class PaymentDiscrepancyKinds
{
    public const string UnknownSession = "UnknownSession";
    public const string AmountMismatch = "AmountMismatch";
    public const string CurrencyMismatch = "CurrencyMismatch";
    public const string CouponOverLimit = "CouponOverLimit";
    public const string RefundRequired = "RefundRequired";
    /// <summary>A session's order_id metadata names a different order than the one the session is bound to. Nothing is changed.</summary>
    public const string SessionMismatch = "SessionMismatch";
    /// <summary>Checkout could not confirm whether Stripe created a session (timeout, 5xx) or the session could not be saved. Open until the order is paid or resumed.</summary>
    public const string CheckoutOutcomeUnknown = "CheckoutOutcomeUnknown";
    /// <summary>A refund would take the order past its total, or the refunded total would be exceeded. The refund is not applied.</summary>
    public const string RefundOverBalance = "RefundOverBalance";
    /// <summary>A refund is in a different currency from the order. The refund is not applied.</summary>
    public const string RefundCurrencyMismatch = "RefundCurrencyMismatch";
    /// <summary>A refund whose payment was not settled yet. Written after the webhook rolls back; open until the refund is applied or terminal.</summary>
    public const string RefundDeferred = "RefundDeferred";
    /// <summary>A RefundDeferred row still unsettled after 24 hours. Still re-checked on every pass; never discarded. Needs an operator.</summary>
    public const string RefundDeferredManualReview = "RefundDeferredManualReview";
}

public interface IPaymentSettlementService
{
    /// <summary>Settles a completed payment. Runs inside the caller's transaction and does not commit.</summary>
    Task<FulfilmentOutcome> FulfilAsync(PaymentProviderEvent evt, CancellationToken ct = default);

    /// <summary>Expires the Pending order for a session that Stripe reported expired. Runs inside the caller's transaction.</summary>
    Task ExpireBySessionAsync(string sessionId, CancellationToken ct = default);

    /// <summary>Expires every Pending order past its window, releases holds, then expires their sessions on Stripe. Returns the number of orders expired.</summary>
    Task<int> ReleaseExpiredReservationsAsync(DateTime nowUtc, CancellationToken ct = default);

    /// <summary>
    /// Handles checkout.session.async_payment_failed. Expires only a Pending order bound to the session and releases its
    /// hold. Settled orders are never changed. Runs inside the caller's transaction and does not commit.
    /// </summary>
    Task ReleaseFailedPaymentAsync(PaymentProviderEvent evt, CancellationToken ct = default);
}

public sealed class PaymentSettlementService(
    ApplicationDbContext db,
    IUnitOfWork uow,
    IClock clock,
    IEnrollmentService enrollments,
    IPaymentGateway gateway,
    ILogger<PaymentSettlementService> logger) : IPaymentSettlementService
{
    public async Task<FulfilmentOutcome> FulfilAsync(PaymentProviderEvent evt, CancellationToken ct = default)
    {
        var outcome = await FulfilCoreAsync(evt, ct);
        // Discrepancies and fulfilment writes are saved here; the caller's transaction commits them together.
        await uow.SaveChangesAsync(ct);
        return outcome;
    }

    public Task ExpireBySessionAsync(string sessionId, CancellationToken ct = default) =>
        // Stripe already reports the session as expired, so no provider call is needed.
        PendingOrderExpiry.ExpireAsync(db, db.Orders.Where(o => o.StripeSessionId == sessionId), ct);

    public async Task ReleaseFailedPaymentAsync(PaymentProviderEvent evt, CancellationToken ct = default)
    {
        if (evt.SessionId is null)
            return;

        var order = await db.Orders.AsNoTracking()
            .Where(o => o.StripeSessionId == evt.SessionId)
            .Select(o => new { o.OrderId })
            .FirstOrDefaultAsync(ct);
        // An unknown session has no order and no hold, so there is nothing to release.
        if (order is null)
            return;

        // The session's order_id metadata must name the order the session is bound to. A mismatch is never released.
        if (evt.OrderId is not null && evt.OrderId != order.OrderId)
        {
            Flag(order.OrderId, PaymentDiscrepancyKinds.SessionMismatch, evt.SessionId,
                $"Async payment failure for session {evt.SessionId} names order {evt.OrderId}, but the session is bound to order {order.OrderId}. No hold was released.",
                clock.UtcNow);
            await uow.SaveChangesAsync(ct);
            return;
        }

        // Pending-only: Paid, PartiallyRefunded and Refunded orders are not downgraded, and a repeated failure finds nothing to do.
        await PendingOrderExpiry.ExpireAsync(db, db.Orders.Where(o => o.OrderId == order.OrderId), ct);
        await uow.SaveChangesAsync(ct);
    }

    public async Task<int> ReleaseExpiredReservationsAsync(DateTime nowUtc, CancellationToken ct = default)
    {
        List<string> sessions;
        await uow.BeginTransactionAsync(ct);
        try
        {
            sessions = await PendingOrderExpiry.ExpireAsync(db, db.Orders.Where(o => o.ExpiresAtUtc <= nowUtc), ct);
            await uow.CommitTransactionAsync(ct);
        }
        catch
        {
            await uow.RollbackTransactionAsync(ct);
            throw;
        }

        // Provider calls happen only after the local expiry is committed.
        foreach (var sessionId in sessions)
        {
            try
            {
                await gateway.ExpireSessionAsync(sessionId, ct);
            }
            catch (PaymentGatewayException ex)
            {
                logger.LogWarning(ex, "Stripe checkout session {SessionId} could not be expired during reconciliation.", sessionId);
            }
        }
        return sessions.Count;
    }

    private async Task<FulfilmentOutcome> FulfilCoreAsync(PaymentProviderEvent evt, CancellationToken ct)
    {
        if (!evt.IsPaid || evt.SessionId is null)
            return FulfilmentOutcome.NotPaid;

        var now = clock.UtcNow;
        var order = await db.Orders.AsNoTracking()
            .Where(o => o.StripeSessionId == evt.SessionId)
            .Select(o => new OrderSnapshot(o.OrderId, o.StudentId, o.Status, o.Total, o.Currency, o.StripePaymentIntentId, o.StripeSessionId))
            .FirstOrDefaultAsync(ct);

        if (order is null)
        {
            // A paid session whose order id is known but never saved (persist failed after Stripe created it) is adopted.
            // Anything else is money for a session EduHub does not know. It must be reviewed, never dropped.
            if (evt.OrderId is null)
            {
                Flag(null, PaymentDiscrepancyKinds.UnknownSession, evt.SessionId,
                    $"Paid session has no order. Payment intent {evt.PaymentIntentId ?? "none"}.", now);
                return FulfilmentOutcome.FlaggedForReview;
            }

            order = await AdoptByOrderIdAsync(evt, now, ct);
            if (order is null)
                return FulfilmentOutcome.FlaggedForReview;
        }

        // A second payment for an order that already has a different payment intent cannot be fulfilled; refunds are Slice 5.
        if (order.StripePaymentIntentId is not null && order.StripePaymentIntentId != evt.PaymentIntentId)
        {
            Flag(order.OrderId, PaymentDiscrepancyKinds.RefundRequired, evt.PaymentIntentId,
                $"Second payment {evt.PaymentIntentId ?? "none"} for an order already paid by {order.StripePaymentIntentId}.", now);
            return FulfilmentOutcome.FlaggedForReview;
        }

        if (order.Status is OrderStatus.Paid or OrderStatus.Refunded or OrderStatus.PartiallyRefunded)
            return FulfilmentOutcome.AlreadyProcessed;

        if (order.Status is not (OrderStatus.Pending or OrderStatus.Expired))
            return FulfilmentOutcome.AlreadyProcessed;

        // Amount and currency come from the verified event, compared with the server-side snapshot.
        var expectedMinor = CurrencyRules.ToMinorUnits(order.Total, order.Currency);
        if (evt.AmountTotalMinor != expectedMinor)
        {
            Flag(order.OrderId, PaymentDiscrepancyKinds.AmountMismatch, evt.SessionId,
                $"Paid {evt.AmountTotalMinor?.ToString() ?? "unknown"} minor units; order total is {expectedMinor}.", now);
            return FulfilmentOutcome.FlaggedForReview;
        }
        if (!string.Equals(evt.Currency, order.Currency, StringComparison.Ordinal))
        {
            Flag(order.OrderId, PaymentDiscrepancyKinds.CurrencyMismatch, evt.SessionId,
                $"Paid in {evt.Currency ?? "unknown"}; order currency is {order.Currency}.", now);
            return FulfilmentOutcome.FlaggedForReview;
        }

        // Conditional on Pending or Expired. A concurrent event that already settled the order changes zero rows.
        var marked = await db.Orders
            .Where(o => o.OrderId == order.OrderId && (o.Status == OrderStatus.Pending || o.Status == OrderStatus.Expired))
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Paid)
                .SetProperty(o => o.PaidAtUtc, (DateTime?)now)
                .SetProperty(o => o.StripePaymentIntentId, evt.PaymentIntentId), ct);
        if (marked == 0)
            return FulfilmentOutcome.AlreadyProcessed;

        // The order is paid, so any unresolved checkout-outcome marker for it is answered.
        await db.PaymentDiscrepancies
            .Where(d => d.OrderId == order.OrderId && d.Kind == PaymentDiscrepancyKinds.CheckoutOutcomeUnknown && d.ResolvedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.ResolvedAtUtc, (DateTime?)now), ct);

        var wasExpired = order.Status == OrderStatus.Expired;
        var overLimit = await SettleCouponAsync(order.OrderId, now, ct);
        // One record per order: the order is fulfilled once, and the check keeps the record idempotent if review re-runs this path.
        if (overLimit && !await db.PaymentDiscrepancies.AnyAsync(d => d.OrderId == order.OrderId && d.Kind == PaymentDiscrepancyKinds.CouponOverLimit, ct))
        {
            Flag(order.OrderId, PaymentDiscrepancyKinds.CouponOverLimit, evt.PaymentIntentId ?? evt.SessionId,
                $"Session {evt.SessionId}, payment intent {evt.PaymentIntentId ?? "none"}: paid after expiry with no coupon uses left. " +
                "Honoured; not counted in UsedCount.", now);
        }

        var items = await db.OrderItems.AsNoTracking()
            .Where(i => i.OrderId == order.OrderId)
            .OrderBy(i => i.LineNumber)
            .Select(i => new { i.CourseId, i.CourseTitle, i.PricePaid })
            .ToListAsync(ct);

        // Cart changes only once the order is Paid (FR-PAY-09): purchased lines leave the cart and the coupon is consumed.
        var purchasedIds = items.Select(i => i.CourseId).ToList();
        await db.CartItems
            .Where(ci => purchasedIds.Contains(ci.CourseId) && ci.Cart.StudentId == order.StudentId)
            .ExecuteDeleteAsync(ct);
        await db.Carts
            .Where(c => c.StudentId == order.StudentId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.CouponCode, (string?)null)
                .SetProperty(c => c.UpdatedAtUtc, now), ct);

        foreach (var item in items)
        {
            var grant = await enrollments.GrantPaidAsync(order.OrderId, order.StudentId, item.CourseId, item.CourseTitle, item.PricePaid, ct);
            if (!grant.Created)
            {
                // The student already had this course, so this payment buys nothing new and needs review.
                Flag(order.OrderId, PaymentDiscrepancyKinds.RefundRequired, evt.PaymentIntentId,
                    $"Course {item.CourseId} was already enrolled; this payment needs review.", now);
                return FulfilmentOutcome.FlaggedForReview;
            }
        }

        return wasExpired ? FulfilmentOutcome.FulfilledAfterExpiry : FulfilmentOutcome.Fulfilled;
    }

    private sealed record OrderSnapshot(
        int OrderId, int StudentId, OrderStatus Status, decimal Total, string Currency, string? StripePaymentIntentId, string? StripeSessionId);

    /// <summary>
    /// Binds a paid session to its order when the session was never saved on the order. Returns the order to fulfil,
    /// or null after recording a discrepancy when the order cannot take this session (already bound, paid, or missing).
    /// </summary>
    private async Task<OrderSnapshot?> AdoptByOrderIdAsync(PaymentProviderEvent evt, DateTime now, CancellationToken ct)
    {
        var candidate = await db.Orders.AsNoTracking()
            .Where(o => o.OrderId == evt.OrderId)
            .Select(o => new OrderSnapshot(o.OrderId, o.StudentId, o.Status, o.Total, o.Currency, o.StripePaymentIntentId, o.StripeSessionId))
            .FirstOrDefaultAsync(ct);

        if (candidate is null)
        {
            Flag(null, PaymentDiscrepancyKinds.UnknownSession, evt.SessionId,
                $"Paid session names order {evt.OrderId}, which does not exist. Payment intent {evt.PaymentIntentId ?? "none"}.", now);
            return null;
        }

        if (candidate.StripeSessionId is not null || candidate.Status is not (OrderStatus.Pending or OrderStatus.Expired))
        {
            // The order already has a different session or is settled, so this payment is a second one and needs refund review (Slice 5).
            Flag(candidate.OrderId, PaymentDiscrepancyKinds.RefundRequired, evt.PaymentIntentId,
                $"Paid session {evt.SessionId} for order {candidate.OrderId}, which is {candidate.Status} and bound to {candidate.StripeSessionId ?? "no session"}.", now);
            return null;
        }

        // Conditional on the order still being unbound and open, so a concurrent bind cannot be overwritten.
        var bound = await db.Orders
            .Where(o => o.OrderId == candidate.OrderId && o.StripeSessionId == null && (o.Status == OrderStatus.Pending || o.Status == OrderStatus.Expired))
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.StripeSessionId, evt.SessionId), ct);
        if (bound == 0)
        {
            Flag(candidate.OrderId, PaymentDiscrepancyKinds.RefundRequired, evt.PaymentIntentId,
                $"Paid session {evt.SessionId} could not be bound to order {candidate.OrderId}; the order changed concurrently.", now);
            return null;
        }

        return candidate with { StripeSessionId = evt.SessionId };
    }

    /// <summary>
    /// Turns the order's coupon hold into a use. A Held reservation is consumed normally. A Released one (after expiry)
    /// is re-consumed only while the limit has room; otherwise the use is counted anyway and returned as over-limit.
    /// </summary>
    private async Task<bool> SettleCouponAsync(int orderId, DateTime now, CancellationToken ct)
    {
        var reservation = await db.CouponReservations.AsNoTracking()
            .Where(r => r.OrderId == orderId)
            .Select(r => new { r.CouponReservationId, r.CouponId, r.Status })
            .FirstOrDefaultAsync(ct);
        if (reservation is null || reservation.Status == CouponReservationStatus.Consumed)
            return false;

        if (reservation.Status == CouponReservationStatus.Held)
        {
            var consumedHold = await db.CouponReservations
                .Where(r => r.CouponReservationId == reservation.CouponReservationId && r.Status == CouponReservationStatus.Held)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, CouponReservationStatus.Consumed), ct);
            if (consumedHold == 1)
            {
                await db.Coupons.Where(c => c.CouponId == reservation.CouponId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(c => c.UsedCount, c => c.UsedCount + 1)
                        .SetProperty(c => c.ReservedCount, c => c.ReservedCount - 1), ct);
            }
            return false;
        }

        // Released: the order expired and its hold was returned. Consume it again only if there is room.
        var consumedReleased = await db.CouponReservations
            .Where(r => r.CouponReservationId == reservation.CouponReservationId && r.Status == CouponReservationStatus.Released)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, CouponReservationStatus.Consumed), ct);
        if (consumedReleased == 0)
            return false;

        var withRoom = await db.Coupons
            .Where(c => c.CouponId == reservation.CouponId && (c.UsageLimit == null || c.UsedCount + c.ReservedCount < c.UsageLimit))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, c => c.UsedCount + 1), ct);
        if (withRoom == 1)
            return false;

        // Exhausted: the paid order is honoured, but UsedCount cannot exceed the limit (CK_Coupon_Usage_Within_Limit).
        // The over-limit use is recorded as a CouponOverLimit discrepancy for review instead of being counted.
        return true;
    }

    private void Flag(int? orderId, string kind, string? stripeObjectId, string detail, DateTime now) =>
        db.PaymentDiscrepancies.Add(new PaymentDiscrepancy
        {
            OrderId = orderId,
            Kind = kind,
            StripeObjectId = stripeObjectId,
            Detail = detail,
            DetectedAtUtc = now,
        });
}
