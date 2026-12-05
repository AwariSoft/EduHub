using Microsoft.Extensions.Options;

namespace EduHub.Services.Commerce;

/// <summary>Commerce settings bound from the "Commerce" section. Validated at startup (ValidateOnStart).</summary>
public sealed class CommerceOptions
{
    public const string Section = "Commerce";

    /// <summary>Platform commission on each paid line, as a percentage (0..100). Snapshotted per order.</summary>
    public decimal CommissionPercent { get; set; } = 20m;

    /// <summary>ISO 4217 currency for all orders. Must be supported by <see cref="CurrencyRules"/>.</summary>
    public string Currency { get; set; } = CurrencyRules.DefaultCurrency;

    /// <summary>Runs the periodic reconciliation worker (expiry of abandoned holds). Tests disable it.</summary>
    public bool ReconciliationEnabled { get; set; } = true;
}

public sealed class CommerceOptionsValidator : IValidateOptions<CommerceOptions>
{
    public ValidateOptionsResult Validate(string? name, CommerceOptions options)
    {
        var errors = new List<string>();
        if (options.CommissionPercent < 0m || options.CommissionPercent > 100m)
            errors.Add($"{CommerceOptions.Section}:CommissionPercent must be between 0 and 100.");
        if (!CurrencyRules.IsSupported(options.Currency))
            errors.Add($"{CommerceOptions.Section}:Currency '{options.Currency}' is not supported. Supported: {string.Join(", ", CurrencyRules.SupportedCodes)}.");

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
