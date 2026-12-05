using EduHub.Services.Commerce;
using EduHub.Services.Payments;
using Xunit;

namespace EduHub.Tests.Unit.Payments;

public class RefundAllocatorTests
{
    private const string Usd = "USD";

    private static RefundLine Line(int orderItemId, int lineNumber, long remainingMinor, decimal pricePaid, decimal platformFee,
        decimal feeReversedSoFar = 0m) =>
        new(orderItemId, lineNumber, remainingMinor, pricePaid, platformFee, feeReversedSoFar);

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Non_positive_amount_is_rejected(long amount)
    {
        Assert.Null(RefundAllocator.Allocate(amount, [Line(1, 1, 1000, 10m, 2m)], Usd));
    }

    [Fact]
    public void Amount_above_the_remaining_balance_is_rejected()
    {
        Assert.Null(RefundAllocator.Allocate(1001, [Line(1, 1, 600, 6m, 1.2m), Line(2, 2, 400, 4m, 0.8m)], Usd));
    }

    [Fact]
    public void Shares_are_proportional_to_original_price_paid()
    {
        // 6.00 and 4.00 originally paid; a 5.00 refund splits 3.00 and 2.00, with fees 0.60 and 0.40.
        var shares = RefundAllocator.Allocate(500, [Line(1, 1, 600, 6m, 1.2m), Line(2, 2, 400, 4m, 0.8m)], Usd)!;

        Assert.Equal(new[] { 300L, 200L }, shares.Select(s => s.AmountMinor));
        Assert.Equal(new[] { 0.6m, 0.4m }, shares.Select(s => s.PlatformFeeReversed));
        Assert.Equal(new[] { 2.4m, 1.6m }, shares.Select(s => s.InstructorEarningReversed));
    }

    [Fact]
    public void Weights_use_original_price_not_remaining_balance()
    {
        // Line 1 originally 9.00 but 1.00 left; line 2 originally 1.00 with 1.00 left. Proportional to 9:1 gives 0.90 and 0.10.
        var shares = RefundAllocator.Allocate(100, [Line(1, 1, 100, 9m, 0m), Line(2, 2, 100, 1m, 0m)], Usd)!;

        Assert.Equal(new[] { 90L, 10L }, shares.Select(s => s.AmountMinor));
    }

    [Fact]
    public void Single_minor_unit_goes_to_lowest_line_number_on_a_tie()
    {
        var shares = RefundAllocator.Allocate(1, [Line(20, 2, 1000, 10m, 2m), Line(10, 1, 1000, 10m, 2m)], Usd)!;

        var only = Assert.Single(shares);
        Assert.Equal(10, only.OrderItemId);
        Assert.Equal(1L, only.AmountMinor);
    }

    [Fact]
    public void Capped_line_receives_no_more_than_its_remaining_balance_and_excess_is_redistributed()
    {
        // Line 1 is weighted 900 but has only 1 minor unit left. Its proportional 450 is capped and the rest goes to line 2.
        var shares = RefundAllocator.Allocate(500, [Line(1, 1, 1, 9m, 0m), Line(2, 2, 1000, 1m, 0m)], Usd)!;

        Assert.Equal(new[] { 1L, 499L }, shares.Select(s => s.AmountMinor));
        Assert.Equal(500L, shares.Sum(s => s.AmountMinor));
    }

    [Fact]
    public void Multiple_instructors_sum_to_the_refund_and_reverse_fees_proportionally()
    {
        var lines = new[] { Line(1, 1, 1000, 10m, 2m), Line(2, 2, 1000, 10m, 3m), Line(3, 3, 1000, 5m, 1m) };

        var shares = RefundAllocator.Allocate(1234, lines, Usd)!;

        Assert.Equal(1234L, shares.Sum(s => s.AmountMinor));
        Assert.Equal(12.34m, shares.Sum(s => CurrencyRules.FromMinorUnits(s.AmountMinor, Usd)));
        foreach (var share in shares)
            Assert.Equal(CurrencyRules.FromMinorUnits(share.AmountMinor, Usd), share.PlatformFeeReversed + share.InstructorEarningReversed);
    }

    [Fact]
    public void Multiple_partials_reverse_exactly_the_snapshot_fee_and_earnings_at_the_final_full_refund()
    {
        // One 10.00 line with a 3.33 fee. Three partials, then the remainder, must reverse the snapshot exactly.
        var priced = new Dictionary<int, (long Remaining, decimal Fee)> { [1] = (1000, 0m) };
        decimal feeTotal = 0m, earningTotal = 0m;

        foreach (var amount in new long[] { 333, 333, 200, 134 })
        {
            var line = Line(1, 1, priced[1].Remaining, 10m, 3.33m, priced[1].Fee);
            var shares = RefundAllocator.Allocate(amount, [line], Usd)!;
            var share = Assert.Single(shares);

            feeTotal += share.PlatformFeeReversed;
            earningTotal += share.InstructorEarningReversed;
            priced[1] = (priced[1].Remaining - share.AmountMinor, priced[1].Fee + share.PlatformFeeReversed);
        }

        Assert.Equal(0L, priced[1].Remaining);
        Assert.Equal(3.33m, feeTotal);
        Assert.Equal(6.67m, earningTotal);
    }

    [Fact]
    public void Full_refund_of_a_partly_refunded_line_reverses_exact_remaining_fee()
    {
        // 10.00 line, 2.00 fee. 4.00 already refunded with 0.80 of fee reversed. The remaining 6.00 reverses the last 1.20.
        var shares = RefundAllocator.Allocate(600, [Line(1, 1, 600, 10m, 2m, 0.8m)], Usd)!;

        var share = Assert.Single(shares);
        Assert.Equal(1.2m, share.PlatformFeeReversed);
        Assert.Equal(4.8m, share.InstructorEarningReversed);
    }

    [Fact]
    public void Full_refund_across_lines_reverses_every_snapshot_exactly()
    {
        var lines = new[] { Line(1, 1, 333, 3.33m, 0.67m), Line(2, 2, 667, 6.67m, 1.33m) };

        var shares = RefundAllocator.Allocate(1000, lines, Usd)!;

        Assert.Equal(1000L, shares.Sum(s => s.AmountMinor));
        Assert.Equal(2.00m, shares.Sum(s => s.PlatformFeeReversed));
        Assert.Equal(8.00m, shares.Sum(s => s.InstructorEarningReversed));
    }

    [Fact]
    public void Zero_shares_are_omitted_and_the_unit_goes_to_the_lowest_line_number()
    {
        // 1 minor unit against weights 100 and 99,900 floors to zero on both lines; the leftover unit goes to line 1.
        var shares = RefundAllocator.Allocate(1, [Line(1, 1, 1000, 1m, 0m), Line(2, 2, 1000, 999m, 0m)], Usd)!;

        var only = Assert.Single(shares);
        Assert.Equal(1, only.OrderItemId);
    }
}
