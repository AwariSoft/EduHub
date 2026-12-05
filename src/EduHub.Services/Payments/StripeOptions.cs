using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace EduHub.Services.Payments;

/// <summary>Stripe settings bound from the "Stripe" section. Secrets come from user-secrets or a production secret store, never source.</summary>
public sealed class StripeOptions
{
    public const string Section = "Stripe";

    /// <summary>Master switch. When false, online checkout is unavailable and the webhook rejects nothing but has no effect.</summary>
    public bool Enabled { get; set; }

    /// <summary>Secret API key. Only test keys (sk_test_ / rk_test_) are accepted by this build.</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Webhook endpoint signing secret (whsec_...).</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>Absolute https origin used to build Checkout success and cancel URLs.</summary>
    public string PublicBaseUrl { get; set; } = string.Empty;

    /// <summary>Development-only escape hatch for a local Stripe CLI whose API version differs from the SDK pin (ADR required).</summary>
    public bool AllowApiVersionMismatch { get; set; }
}

public sealed class StripeOptionsValidator(IHostEnvironment environment) : IValidateOptions<StripeOptions>
{
    public ValidateOptionsResult Validate(string? name, StripeOptions options)
    {
        var errors = new List<string>();

        if (options.AllowApiVersionMismatch && !environment.IsDevelopment())
            errors.Add($"{StripeOptions.Section}:AllowApiVersionMismatch is permitted only in Development.");

        if (options.Enabled)
        {
            if (!options.SecretKey.StartsWith("sk_test_", StringComparison.Ordinal) && !options.SecretKey.StartsWith("rk_test_", StringComparison.Ordinal))
                errors.Add($"{StripeOptions.Section}:SecretKey must be a test-mode key (sk_test_ or rk_test_).");
            if (!options.WebhookSecret.StartsWith("whsec_", StringComparison.Ordinal))
                errors.Add($"{StripeOptions.Section}:WebhookSecret must be set (whsec_...) when Stripe is enabled.");
            if (!Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                errors.Add($"{StripeOptions.Section}:PublicBaseUrl must be an absolute https URL when Stripe is enabled.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
