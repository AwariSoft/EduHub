using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Payments;

public enum RefundOutcome
{
    /// <summary>The refund was recorded in the ledger and applied to the order, its lines and enrolments.</summary>
    Applied,
    /// <summary>This Stripe refund id is already in the ledger; nothing changed.</summary>
    AlreadyApplied,
    /// <summary>The refund is not succeeded (pending, failed or canceled); nothing is recorded yet.</summary>
    Ignored,
    /// <summary>The refund cannot be applied as-is and was recorded as a PaymentDiscrepancy. The ledger is unchanged.</summary>
    FlaggedForReview,
    /// <summary>
    /// The refund is on a second payment for an order that is already flagged RefundRequired. Nothing is recorded on the
    /// order or its enrolments. Reconciliation closes the flag once Stripe shows the payment fully refunded.
    /// </summary>
    DuplicatePaymentRefund,
}

public interface IPaymentRefundService
{
    /// <summary>
    /// Applies a verified refund event. Runs inside the caller's transaction and does not commit.
    /// Throws <see cref="PaymentEventDeferredException"/> when the payment's order is not settled yet.
    /// Any terminal outcome also resolves an open RefundDeferred or RefundDeferredManualReview record for the same refund.
    /// </summary>
    Task<RefundOutcome> ApplyAsync(PaymentProviderEvent evt, CancellationToken ct = default);
}

public sealed class PaymentRefundService(ApplicationDbContext db, IUnitOfWork uow, IClock clock) : IPaymentRefundService
{
    private static readonly OrderStatus[] SettledStatuses = [OrderStatus.Paid, OrderStatus.PartiallyRefunded, OrderStatus.Refunded];

    public async Task<RefundOutcome> ApplyAsync(PaymentProviderEvent evt, CancellationToken ct = default)
    {
        var outcome = await ApplyCoreAsync(evt, ct);

        // A pending refund is not terminal, so its deferral stays open until Stripe reports succeeded, failed or canceled.
        if (evt.RefundStatus == "pending")
            return outcome;

        await db.PaymentDiscrepancies
            .Where(d => (d.Kind == PaymentDiscrepancyKinds.RefundDeferred || d.Kind == PaymentDiscrepancyKinds.RefundDeferredManualReview)
                && d.StripeObjectId == evt.RefundId && d.ResolvedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.ResolvedAtUtc, (DateTime?)clock.UtcNow), ct);
        return outcome;
    }

    private async Task<RefundOutcome> ApplyCoreAsync(PaymentProviderEvent evt, CancellationToken ct)
    {
        if (evt.RefundId is null || evt.RefundAmountMinor is null || evt.Currency is null)
            throw new ArgumentException("Refund event is missing its refund fields.", nameof(evt));

        // Only succeeded refunds move money. Pending refunds are re-announced when they succeed, and failed ones never did.
        if (evt.RefundStatus != "succeeded")
            return RefundOutcome.Ignored;

        if (evt.PaymentIntentId is null)
        {
            await FlagAsync(null, PaymentDiscrepancyKinds.UnknownSession, evt.RefundId,
                $"Refund {evt.RefundId} names no payment intent and cannot be matched to an order.", ct);
            await uow.SaveChangesAsync(ct);
            return RefundOutcome.FlaggedForReview;
        }

        // Lock the order before any read that feeds the allocation. A no-op update takes the row lock, so concurrent
        // refunds for the same order run one at a time and each sees the others' committed totals.
        var locked = await db.Orders
            .Where(o => o.StripePaymentIntentId == evt.PaymentIntentId && SettledStatuses.Contains(o.Status))
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.RefundedTotal, o => o.RefundedTotal), ct);
        if (locked == 0)
        {
            // A second payment for an order that was already flagged: the money is returned by Stripe, the order is not touched.
            if (await db.PaymentDiscrepancies.AnyAsync(d => d.Kind == PaymentDiscrepancyKinds.RefundRequired
                    && d.StripeObjectId == evt.PaymentIntentId && d.ResolvedAtUtc == null, ct))
            {
                await uow.SaveChangesAsync(ct);
                return RefundOutcome.DuplicatePaymentRefund;
            }

            // Not matched to a settled order yet (the payment event may still be ahead of this one). Stripe retries it.
            throw new PaymentEventDeferredException($"Refund {evt.RefundId} is waiting for its payment to be settled.");
        }

        var order = await db.Orders.AsNoTracking()
            .Where(o => o.StripePaymentIntentId == evt.PaymentIntentId)
            .Select(o => new { o.OrderId, o.Total, o.Currency, o.RefundedTotal })
            .SingleAsync(ct);

        // Replays of a refund already in the ledger are counted once.
        if (await db.OrderRefunds.AnyAsync(r => r.StripeRefundId == evt.RefundId, ct))
            return RefundOutcome.AlreadyApplied;

        if (!string.Equals(evt.Currency, order.Currency, StringComparison.Ordinal))
            return await FlagAndSaveAsync(order.OrderId, PaymentDiscrepancyKinds.RefundCurrencyMismatch, evt.RefundId,
                $"Refund {evt.RefundId} is in {evt.Currency}; order currency is {order.Currency}. Not applied.", ct);

        var amountMinor = evt.RefundAmountMinor.Value;
        var amount = CurrencyRules.FromMinorUnits(amountMinor, order.Currency);
        if (amount > order.Total - order.RefundedTotal)
            return await FlagAndSaveAsync(order.OrderId, PaymentDiscrepancyKinds.RefundOverBalance, evt.RefundId,
                $"Refund {evt.RefundId} of {amount} exceeds the remaining balance of {order.Total - order.RefundedTotal}. Not applied.", ct);

        var items = await db.OrderItems.AsNoTracking()
            .Where(i => i.OrderId == order.OrderId)
            .OrderBy(i => i.LineNumber)
            .Select(i => new { i.OrderItemId, i.LineNumber, i.PricePaid, i.PlatformFee })
            .ToListAsync(ct);
        var reversed = await db.OrderItemRefunds.AsNoTracking()
            .Where(r => r.OrderItem.OrderId == order.OrderId)
            .GroupBy(r => r.OrderItemId)
            .Select(g => new { OrderItemId = g.Key, Amount = g.Sum(x => x.Amount), Fee = g.Sum(x => x.PlatformFeeReversed) })
            .ToListAsync(ct);

        var lines = items.Select(i =>
        {
            var done = reversed.FirstOrDefault(r => r.OrderItemId == i.OrderItemId);
            var remaining = i.PricePaid - (done?.Amount ?? 0m);
            return new RefundLine(i.OrderItemId, i.LineNumber, CurrencyRules.ToMinorUnits(remaining, order.Currency),
                i.PricePaid, i.PlatformFee, done?.Fee ?? 0m);
        }).ToList();

        var shares = RefundAllocator.Allocate(amountMinor, lines, order.Currency);
        if (shares is null)
            return await FlagAndSaveAsync(order.OrderId, PaymentDiscrepancyKinds.RefundOverBalance, evt.RefundId,
                $"Refund {evt.RefundId} could not be allocated across the order lines. Not applied.", ct);

        var newTotal = order.RefundedTotal + amount;
        var newStatus = newTotal == order.Total ? OrderStatus.Refunded : OrderStatus.PartiallyRefunded;
        var now = clock.UtcNow;

        // Conditional guard: the lock above makes this succeed, but a zero count must never be silently applied.
        var applied = await db.Orders
            .Where(o => o.OrderId == order.OrderId && SettledStatuses.Contains(o.Status) && o.RefundedTotal + amount <= o.Total)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.RefundedTotal, o => o.RefundedTotal + amount)
                .SetProperty(o => o.RefundedAtUtc, (DateTime?)now)
                .SetProperty(o => o.Status, newStatus), ct);
        if (applied == 0)
            return await FlagAndSaveAsync(order.OrderId, PaymentDiscrepancyKinds.RefundOverBalance, evt.RefundId,
                $"Refund {evt.RefundId} changed the order balance concurrently. Not applied.", ct);

        // Append-only ledger: written only from a verified, succeeded event, keyed by the Stripe refund id.
        db.OrderRefunds.Add(new OrderRefund
        {
            OrderId = order.OrderId,
            StripeRefundId = evt.RefundId,
            Amount = amount,
            Currency = order.Currency,
            CreatedAtUtc = now,
            ItemRefunds = shares.Select(s => new OrderItemRefund
            {
                OrderItemId = s.OrderItemId,
                Amount = CurrencyRules.FromMinorUnits(s.AmountMinor, order.Currency),
                PlatformFeeReversed = s.PlatformFeeReversed,
                InstructorEarningReversed = CurrencyRules.FromMinorUnits(s.AmountMinor, order.Currency) - s.PlatformFeeReversed,
            }).ToList(),
        });

        if (newStatus == OrderStatus.Refunded)
        {
            // BR-21: a full refund removes only the access this order granted. Other enrolments are untouched.
            await db.Enrollments
                .Where(e => e.OrderId == order.OrderId && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Status, EnrollmentStatus.Revoked)
                    .SetProperty(e => e.RevokedAtUtc, (DateTime?)now)
                    .SetProperty(e => e.RevokedReason, "Order fully refunded"), ct);
        }

        await uow.SaveChangesAsync(ct);
        return RefundOutcome.Applied;
    }

    /// <summary>Records a review item once per refund id and kind, so a redelivered event does not add duplicates.</summary>
    private async Task<RefundOutcome> FlagAndSaveAsync(int orderId, string kind, string refundId, string detail, CancellationToken ct)
    {
        await FlagAsync(orderId, kind, refundId, detail, ct);
        await uow.SaveChangesAsync(ct);
        return RefundOutcome.FlaggedForReview;
    }

    private async Task FlagAsync(int? orderId, string kind, string refundId, string detail, CancellationToken ct)
    {
        if (await db.PaymentDiscrepancies.AnyAsync(d => d.Kind == kind && d.StripeObjectId == refundId, ct))
            return;

        db.PaymentDiscrepancies.Add(new PaymentDiscrepancy
        {
            OrderId = orderId,
            Kind = kind,
            StripeObjectId = refundId,
            Detail = detail,
            DetectedAtUtc = clock.UtcNow,
        });
    }
}
