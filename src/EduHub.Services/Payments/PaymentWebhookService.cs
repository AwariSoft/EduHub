using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Common;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Payments;

public enum WebhookOutcome
{
    /// <summary>The event was recorded and applied (or deliberately ignored) in this call.</summary>
    Processed,
    /// <summary>The event was already processed earlier; acknowledge it without changes.</summary>
    Duplicate,
    /// <summary>The event is recorded but not yet processed; Stripe should retry later.</summary>
    InProgress,
}

public interface IPaymentWebhookService
{
    /// <summary>
    /// Verifies, records and applies one Stripe event. Throws <see cref="PaymentWebhookRejectedException"/> for a bad
    /// signature or payload. Any other exception rolls back the event so Stripe retries it.
    /// </summary>
    Task<WebhookOutcome> HandleAsync(string rawBody, string signatureHeader, CancellationToken ct = default);
}

public sealed class PaymentWebhookService(
    ApplicationDbContext db,
    IUnitOfWork uow,
    IClock clock,
    IPaymentGateway gateway,
    IPaymentSettlementService settlement,
    IPaymentRefundService refunds) : IPaymentWebhookService
{
    public async Task<WebhookOutcome> HandleAsync(string rawBody, string signatureHeader, CancellationToken ct = default)
    {
        // Signature is verified before any database access.
        var evt = gateway.VerifyWebhook(rawBody, signatureHeader);

        await uow.BeginTransactionAsync(ct);
        try
        {
            // The inbox row and the effects of the event commit together, so a failure leaves no half-applied event.
            db.StripeEvents.Add(new StripeEvent
            {
                EventId = evt.EventId,
                EventType = evt.EventType,
                ReceivedAtUtc = clock.UtcNow,
                Attempts = 1,
            });
            try
            {
                await uow.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (SqlErrors.IsUniqueViolation(ex))
            {
                // UX_StripeEvent_EventId: another delivery of this event already recorded it.
                await uow.RollbackTransactionAsync(ct);
                return await ExistingOutcomeAsync(evt.EventId, ct);
            }

            await DispatchAsync(evt, ct);

            var now = clock.UtcNow;
            await db.StripeEvents
                .Where(e => e.EventId == evt.EventId)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.ProcessedAtUtc, (DateTime?)now), ct);
            await uow.CommitTransactionAsync(ct);
            return WebhookOutcome.Processed;
        }
        catch (PaymentEventDeferredException)
        {
            // The rollback removes anything written in this transaction, so the deferral is recorded afterwards.
            await uow.RollbackTransactionAsync(ct);
            await RecordDeferredRefundAsync(evt);
            throw;
        }
        catch
        {
            await uow.RollbackTransactionAsync(ct);
            throw;
        }
    }

    /// <summary>
    /// Keeps a refund that arrived before its payment settled, so the worker can recover it if Stripe's retries stop.
    /// Runs outside the rolled-back transaction and dedupes on the refund id. Uses no cancellation token so the record
    /// is kept even when the caller has gone.
    /// </summary>
    private async Task RecordDeferredRefundAsync(PaymentProviderEvent evt)
    {
        var refundId = evt.RefundId!;
        // Checks both kinds: a deferral moved to manual review is still open and must not be duplicated by redelivery.
        var alreadyOpen = await db.PaymentDiscrepancies.AnyAsync(d =>
            (d.Kind == PaymentDiscrepancyKinds.RefundDeferred || d.Kind == PaymentDiscrepancyKinds.RefundDeferredManualReview)
            && d.StripeObjectId == refundId && d.ResolvedAtUtc == null, CancellationToken.None);
        if (alreadyOpen)
            return;

        // Correlation (payment intent, amount, currency) is kept in Detail so recovery and operators can identify the refund without Stripe.
        db.PaymentDiscrepancies.Add(new PaymentDiscrepancy
        {
            Kind = PaymentDiscrepancyKinds.RefundDeferred,
            StripeObjectId = refundId,
            Detail = $"Refund {refundId} on payment intent {evt.PaymentIntentId} for {evt.RefundAmountMinor} {evt.Currency} (minor units) "
                + "arrived before its payment settled. Recovery re-fetches it from Stripe.",
            DetectedAtUtc = clock.UtcNow,
        });
        await uow.SaveChangesAsync(CancellationToken.None);
    }

    private async Task DispatchAsync(PaymentProviderEvent evt, CancellationToken ct)
    {
        switch (evt.EventType)
        {
            case "checkout.session.completed":
            case "checkout.session.async_payment_succeeded":
                await settlement.FulfilAsync(evt, ct);
                break;
            case "checkout.session.expired":
                if (evt.SessionId is not null)
                    await settlement.ExpireBySessionAsync(evt.SessionId, ct);
                break;
            case "checkout.session.async_payment_failed":
                await settlement.ReleaseFailedPaymentAsync(evt, ct);
                break;
            case "refund.created":
            case "refund.updated":
                // Card refunds can succeed at creation with no later refund.updated, so both events are handled.
                // Only succeeded refunds are applied; pending and failed states are ignored, and StripeRefundId dedupes.
                await refunds.ApplyAsync(evt, ct);
                break;
            default:
                // Other event types are recorded in the inbox and deliberately ignored.
                break;
        }
    }

    private async Task<WebhookOutcome> ExistingOutcomeAsync(string eventId, CancellationToken ct)
    {
        // Null means no row is visible (the first delivery rolled back); the caller treats that as retryable.
        var existing = await db.StripeEvents.AsNoTracking()
            .Where(e => e.EventId == eventId)
            .Select(e => new { Processed = e.ProcessedAtUtc != null })
            .FirstOrDefaultAsync(ct);

        return existing is { Processed: true } ? WebhookOutcome.Duplicate : WebhookOutcome.InProgress;
    }
}
