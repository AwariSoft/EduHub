namespace EduHub.Services.Commerce;

/// <summary>
/// Single source of currency precision and minimum charge (plan section 3). A currency is supported only when it has
/// an entry here, so every currency used by orders has a defined minor unit and minimum.
/// shortcut: USD only until another currency's minimum charge is approved, add an entry here to enable it, upgrade when needed.
/// </summary>
public static class CurrencyRules
{
    public const string DefaultCurrency = "USD";

    private static readonly IReadOnlyDictionary<string, (int Exponent, decimal MinimumCharge)> Rules =
        new Dictionary<string, (int, decimal)> { [DefaultCurrency] = (2, 0.50m) };

    public static IEnumerable<string> SupportedCodes => Rules.Keys;

    public static bool IsSupported(string? currency) => currency is not null && Rules.ContainsKey(currency);

    /// <summary>Rounds to the currency minor unit (midpoints away from zero).</summary>
    public static decimal Round(decimal amount, string currency) =>
        Math.Round(amount, Rules[currency].Exponent, MidpointRounding.AwayFromZero);

    /// <summary>Smallest non-zero total that checkout accepts (0 &lt; Total &lt; minimum is rejected).</summary>
    public static decimal MinimumCharge(string currency) => Rules[currency].MinimumCharge;

    /// <summary>Converts an amount that is already at minor-unit precision to Stripe's integer amount.</summary>
    public static long ToMinorUnits(decimal amount, string currency)
    {
        var exponent = Rules[currency].Exponent;
        if (Math.Round(amount, exponent, MidpointRounding.AwayFromZero) != amount)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Amount has more precision than the currency minor unit.");
        return (long)(amount * (long)Math.Pow(10, exponent));
    }

    public static decimal FromMinorUnits(long minorUnits, string currency) =>
        minorUnits / (decimal)Math.Pow(10, Rules[currency].Exponent);
}
