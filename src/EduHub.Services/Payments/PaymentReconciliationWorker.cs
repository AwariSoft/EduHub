using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EduHub.Services.Payments;

/// <summary>
/// Periodically expires abandoned checkouts and releases their coupon holds. Each pass runs in its own scope so a
/// failed pass does not leave state behind, and the next pass starts clean.
/// </summary>
public sealed class PaymentReconciliationWorker(
    IServiceScopeFactory scopes,
    IOptions<CommerceOptions> options,
    ILogger<PaymentReconciliationWorker> logger) : BackgroundService
{
    internal static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ReconciliationEnabled)
            return;

        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // A failed pass is retried on the next tick; the worker itself keeps running.
                logger.LogError(ex, "Payment reconciliation pass failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Runs one pass and returns the number of orders expired. Refund recovery runs after expiry, in its own scope.</summary>
    internal async Task<int> RunOnceAsync(CancellationToken ct)
    {
        int expired;
        using (var scope = scopes.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var settlement = scope.ServiceProvider.GetRequiredService<IPaymentSettlementService>();
            expired = await settlement.ReleaseExpiredReservationsAsync(clock.UtcNow, ct);
            if (expired > 0)
                logger.LogInformation("Payment reconciliation expired {Count} abandoned checkout(s).", expired);
        }

        using (var scope = scopes.CreateScope())
        {
            var recovery = scope.ServiceProvider.GetRequiredService<IPaymentRecoveryService>();
            await recovery.RecoverDeferredRefundsAsync(ct);
            await recovery.ReconcileRefundRequiredAsync(ct);
        }
        return expired;
    }
}
