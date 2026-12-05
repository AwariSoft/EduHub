namespace EduHub.Services.Commerce;

/// <summary>
/// Purchase-time commission split. Used by every path that creates an order (free Paid now, Stripe later) so the
/// rule lives in one place. Results are written once and never recalculated.
/// </summary>
public static class FinancialSnapshot
{
    public static (decimal PlatformFee, decimal InstructorEarning) Split(decimal pricePaid, decimal commissionPercent, string currency)
    {
        var fee = CurrencyRules.Round(pricePaid * commissionPercent / 100m, currency);
        return (fee, pricePaid - fee);
    }
}
