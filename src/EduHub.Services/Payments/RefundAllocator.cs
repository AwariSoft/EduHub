using EduHub.Services.Commerce;

namespace EduHub.Services.Payments;

/// <summary>One order line as seen by the allocator. PricePaid and PlatformFee are the immutable purchase-time snapshot.</summary>
public sealed record RefundLine(
    int OrderItemId,
    int LineNumber,
    long RemainingMinor,
    decimal PricePaid,
    decimal PlatformFee,
    decimal PlatformFeeReversedSoFar);

public sealed record RefundShare(int OrderItemId, long AmountMinor, decimal PlatformFeeReversed, decimal InstructorEarningReversed);

/// <summary>
/// Splits a refund across order lines in proportion to each line's original PricePaid (ADR-0009 amendment 13, as
/// replaced by the Slice 5 hardening pass). Shares are floored in minor units; leftover minor units go one each to
/// lines in LineNumber order. A line can never receive more than its remaining balance, so excess from a capped line
/// is redistributed proportionally to lines that still have capacity. Fee reversal is rounded from the proportional
/// fee and clamped so that cumulative fee and instructor reversals never exceed their snapshots.
/// </summary>
public static class RefundAllocator
{
    /// <summary>Returns null when the amount is not positive or exceeds what the lines can still refund.</summary>
    public static IReadOnlyList<RefundShare>? Allocate(long amountMinor, IReadOnlyList<RefundLine> lines, string currency)
    {
        var totalRemaining = lines.Sum(l => l.RemainingMinor);
        if (amountMinor <= 0 || totalRemaining <= 0 || amountMinor > totalRemaining)
            return null;

        var ordered = lines.OrderBy(l => l.LineNumber).ToArray();
        var shares = DistributeMinorUnits(amountMinor, ordered, currency);

        var result = new List<RefundShare>();
        for (var i = 0; i < ordered.Length; i++)
        {
            var line = ordered[i];
            var share = shares[i];
            if (share == 0)
                continue;

            var shareAmount = CurrencyRules.FromMinorUnits(share, currency);
            var remainingAmount = CurrencyRules.FromMinorUnits(line.RemainingMinor, currency);
            var feeRemaining = line.PlatformFee - line.PlatformFeeReversedSoFar;
            var earningRemaining = remainingAmount - feeRemaining;

            // Proportional fee for this share, clamped so the line's remaining fee and earnings are never over-reversed.
            var proportionalFee = line.PricePaid == 0m
                ? 0m
                : CurrencyRules.Round(shareAmount * line.PlatformFee / line.PricePaid, currency);
            var feeFloor = Math.Max(0m, shareAmount - earningRemaining);
            var feeCeiling = Math.Min(shareAmount, feeRemaining);
            var fee = Math.Min(Math.Max(proportionalFee, feeFloor), feeCeiling);

            result.Add(new RefundShare(line.OrderItemId, share, fee, shareAmount - fee));
        }
        return result;
    }

    /// <summary>
    /// Water-fills amountMinor across lines proportionally to PricePaid, never exceeding each line's remaining balance.
    /// Each pass either completes the amount or saturates at least one line, so it terminates.
    /// </summary>
    private static long[] DistributeMinorUnits(long amountMinor, RefundLine[] ordered, string currency)
    {
        var weights = ordered.Select(l => CurrencyRules.ToMinorUnits(l.PricePaid, currency)).ToArray();
        var shares = new long[ordered.Length];
        var left = amountMinor;

        while (left > 0)
        {
            var open = Enumerable.Range(0, ordered.Length)
                .Where(i => ordered[i].RemainingMinor - shares[i] > 0)
                .ToArray();
            var weightSum = open.Sum(i => weights[i]);

            long added = 0;
            foreach (var i in open)
            {
                var weight = weightSum > 0 ? weights[i] : ordered[i].RemainingMinor;
                var total = weightSum > 0 ? weightSum : open.Sum(j => ordered[j].RemainingMinor);
                var proportional = (long)Math.Floor((decimal)left * weight / total);
                var add = Math.Min(proportional, ordered[i].RemainingMinor - shares[i]);
                shares[i] += add;
                added += add;
            }
            left -= added;

            // Floor loses less than one minor unit per line, so the leftover is placed one unit at a time in LineNumber order.
            foreach (var i in open)
            {
                if (left == 0)
                    break;
                if (ordered[i].RemainingMinor - shares[i] > 0)
                {
                    shares[i]++;
                    left--;
                }
            }
        }
        return shares;
    }
}
