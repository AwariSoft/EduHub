using EduHub.Data;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduHub.Services.Payments;

public interface IPaymentRecoveryService
{
    /// <summary>Re-fetches open deferred refunds from Stripe and applies those that are now settled. Returns the number applied.</summary>
    Task<int> RecoverDeferredRefundsAsync(CancellationToken ct = default);

    /// <summary>Closes open RefundRequired markers whose payment intent Stripe reports as fully refunded. Returns the number closed.</summary>
    Task<int> ReconcileRefundRequiredAsync(CancellationToken ct = default);
}

/// <summary>
/// Recovery for money events that could not be applied on delivery. Each row is handled in its own transaction and a
/// failing row is logged and skipped, so one bad row never blocks the rest of the batch. Deferred refunds are never
/// discarded: they stay open until applied or terminal, and move to manual review once they age past the window.
/// </summary>
public sealed class PaymentRecoveryService(
    ApplicationDbContext db,
    IUnitOfWork uow,
    IClock clock,
    IPaymentGateway gateway,
    IPaymentRefundService refunds,
    ILogger<PaymentRecoveryService> logger) : IPaymentRecoveryService
{
    internal const int BatchSize = 50;

    /// <summary>A deferred refund still unsettled after this long moves to manual review. It is still re-checked on every pass.</summary>
    internal static readonly TimeSpan EscalationAfter = TimeSpan.FromHours(24);

    private sealed record OpenRefund(int DiscrepancyId, string Kind, string? RefundId, DateTime DetectedAtUtc);

    public async Task<int> RecoverDeferredRefundsAsync(CancellationToken ct = default)
    {
        // Each kind has its own batch, so a backlog in manual review cannot stop new deferrals from being checked.
        var open = (await OpenRefundsAsync(PaymentDiscrepancyKinds.RefundDeferred, ct))
            .Concat(await OpenRefundsAsync(PaymentDiscrepancyKinds.RefundDeferredManualReview, ct))
            .ToList();

        var applied = 0;
        foreach (var row in open)
        {
            if (row.RefundId is null)
            {
                // Written by this codebase with a refund id, so this is a corrupt row. Logged loudly; it stays open.
                logger.LogWarning("Deferred refund discrepancy {DiscrepancyId} has no refund id and cannot be recovered automatically; manual review required.",
                    row.DiscrepancyId);
                continue;
            }

            if (row.Kind == PaymentDiscrepancyKinds.RefundDeferred && clock.UtcNow - row.DetectedAtUtc > EscalationAfter)
                await EscalateAsync(row, ct);
            else if (row.Kind == PaymentDiscrepancyKinds.RefundDeferredManualReview)
                logger.LogWarning("Deferred refund {RefundId} is awaiting manual review (open since {DetectedAtUtc:O}); it is still re-checked on each pass.",
                    row.RefundId, row.DetectedAtUtc);

            try
            {
                var refund = await gateway.GetRefundAsync(row.RefundId, ct);
                if (refund.Status == "pending")
                    continue;

                var evt = new PaymentProviderEvent(
                    EventId: "recovery:" + refund.RefundId,
                    EventType: "refund.updated",
                    SessionId: null,
                    PaymentIntentId: refund.PaymentIntentId,
                    AmountTotalMinor: refund.AmountMinor,
                    Currency: refund.Currency,
                    IsPaid: false,
                    RefundId: refund.RefundId,
                    RefundAmountMinor: refund.AmountMinor,
                    RefundStatus: refund.Status);

                await uow.BeginTransactionAsync(ct);
                try
                {
                    await refunds.ApplyAsync(evt, ct);
                    await uow.CommitTransactionAsync(ct);
                    applied++;
                }
                catch (PaymentEventDeferredException)
                {
                    // The payment is still not settled. The row stays open for the next pass.
                    await uow.RollbackTransactionAsync(ct);
                }
                catch
                {
                    await uow.RollbackTransactionAsync(ct);
                    throw;
                }
            }
            catch (PaymentGatewayException ex)
            {
                logger.LogWarning(ex, "Could not re-fetch deferred refund {RefundId}; it will be retried on the next pass.", row.RefundId);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Deferred refund {RefundId} could not be recovered; it stays open and is retried on the next pass.", row.RefundId);
            }
        }
        return applied;
    }

    public async Task<int> ReconcileRefundRequiredAsync(CancellationToken ct = default)
    {
        // Only payment intents are checked. A RefundRequired marker names the second payment intent it refers to.
        var open = await db.PaymentDiscrepancies.AsNoTracking()
            .Where(d => d.Kind == PaymentDiscrepancyKinds.RefundRequired && d.ResolvedAtUtc == null
                && d.StripeObjectId != null && d.StripeObjectId.StartsWith("pi_"))
            .OrderBy(d => d.PaymentDiscrepancyId)
            .Take(BatchSize)
            .Select(d => new { d.PaymentDiscrepancyId, PaymentIntentId = d.StripeObjectId! })
            .ToListAsync(ct);

        var closed = 0;
        foreach (var item in open)
        {
            try
            {
                var intent = await gateway.GetPaymentIntentAsync(item.PaymentIntentId, ct);

                // Closed only when Stripe reports the full amount back. A partial refund leaves the marker open.
                if (intent.AmountReceivedMinor <= 0 || intent.AmountRefundedMinor < intent.AmountReceivedMinor)
                    continue;

                await db.PaymentDiscrepancies
                    .Where(d => d.PaymentDiscrepancyId == item.PaymentDiscrepancyId && d.ResolvedAtUtc == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(d => d.ResolvedAtUtc, (DateTime?)clock.UtcNow), ct);
                closed++;
            }
            catch (PaymentGatewayException ex)
            {
                logger.LogWarning(ex, "Could not check payment intent {PaymentIntentId} for RefundRequired.", item.PaymentIntentId);
            }
        }
        return closed;
    }

    private async Task<List<OpenRefund>> OpenRefundsAsync(string kind, CancellationToken ct) =>
        await db.PaymentDiscrepancies.AsNoTracking()
            .Where(d => d.Kind == kind && d.ResolvedAtUtc == null)
            .OrderBy(d => d.DetectedAtUtc)
            .Take(BatchSize)
            .Select(d => new OpenRefund(d.PaymentDiscrepancyId, d.Kind, d.StripeObjectId, d.DetectedAtUtc))
            .ToListAsync(ct);

    /// <summary>
    /// Moves an overdue deferral to manual review. The conditional update means only one pass logs the transition, and the
    /// row stays open, so a later settlement still applies it.
    /// </summary>
    private async Task EscalateAsync(OpenRefund row, CancellationToken ct)
    {
        var moved = await db.PaymentDiscrepancies
            .Where(d => d.PaymentDiscrepancyId == row.DiscrepancyId && d.Kind == PaymentDiscrepancyKinds.RefundDeferred && d.ResolvedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.Kind, PaymentDiscrepancyKinds.RefundDeferredManualReview), ct);
        if (moved == 1)
            logger.LogWarning("Deferred refund {RefundId} has been unsettled since {DetectedAtUtc:O}; moved to manual review. It is not discarded.",
                row.RefundId, row.DetectedAtUtc);
    }
}
