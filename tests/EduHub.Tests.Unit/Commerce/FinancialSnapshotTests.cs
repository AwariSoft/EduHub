using EduHub.Services.Commerce;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduHub.Tests.Unit.Commerce;

public class FinancialSnapshotTests
{
    [Fact]
    public void Split_applies_commission_and_fee_plus_earning_equals_price()
    {
        var (fee, earning) = FinancialSnapshot.Split(10m, 20m, "USD");

        Assert.Equal(2m, fee);
        Assert.Equal(8m, earning);
        Assert.Equal(10m, fee + earning);
    }

    [Fact]
    public void Split_rounds_fee_to_minor_unit_midpoint_away_from_zero_and_keeps_sum_exact()
    {
        // 0.125 * 20% = 0.025 -> fee 0.03 (AwayFromZero); earning takes the remainder so the split is exact.
        var (fee, earning) = FinancialSnapshot.Split(0.125m, 20m, "USD");

        Assert.Equal(0.03m, fee);
        Assert.Equal(0.095m, earning);
        Assert.Equal(0.125m, fee + earning);
    }

    [Fact]
    public void Split_of_zero_price_is_zero_fee_and_zero_earning()
    {
        var (fee, earning) = FinancialSnapshot.Split(0m, 20m, "USD");

        Assert.Equal(0m, fee);
        Assert.Equal(0m, earning);
    }

    [Fact]
    public void Split_at_commission_boundaries()
    {
        var none = FinancialSnapshot.Split(19.99m, 0m, "USD");
        var all = FinancialSnapshot.Split(19.99m, 100m, "USD");

        Assert.Equal((0m, 19.99m), none);
        Assert.Equal((19.99m, 0m), all);
    }

    [Fact]
    public void Split_invariant_holds_for_awkward_amounts()
    {
        (decimal Price, decimal Percent)[] cases = [(19.99m, 20m), (0.01m, 33m), (123.45m, 17.5m), (9.99m, 33.33m)];

        foreach (var (price, percent) in cases)
        {
            var (fee, earning) = FinancialSnapshot.Split(price, percent, "USD");

            Assert.True(fee >= 0m && earning >= 0m, $"negative split for {price}@{percent}");
            Assert.Equal(price, fee + earning);
            Assert.Equal(decimal.Round(fee, 2), fee);
        }
    }

    [Fact]
    public void Currency_rules_define_usd_precision_and_minimum_charge()
    {
        Assert.True(CurrencyRules.IsSupported("USD"));
        Assert.False(CurrencyRules.IsSupported("EUR"));
        Assert.False(CurrencyRules.IsSupported(null));
        Assert.Equal(0.50m, CurrencyRules.MinimumCharge("USD"));
        Assert.Equal(1.01m, CurrencyRules.Round(1.005m, "USD"));
    }

    [Fact]
    public void Options_validator_accepts_defaults()
    {
        var result = new CommerceOptionsValidator().Validate(null, new CommerceOptions());

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(-0.01, "USD")]
    [InlineData(100.01, "USD")]
    [InlineData(20, "EUR")]
    public void Options_validator_rejects_out_of_range_commission_or_unsupported_currency(decimal commission, string currency)
    {
        var result = new CommerceOptionsValidator().Validate(null,
            new CommerceOptions { CommissionPercent = commission, Currency = currency });

        Assert.True(result.Failed);
    }
}
