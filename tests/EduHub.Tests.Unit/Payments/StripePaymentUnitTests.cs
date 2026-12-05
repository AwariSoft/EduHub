using System.Security.Cryptography;
using System.Text;
using EduHub.Services.Commerce;
using EduHub.Services.Common;
using EduHub.Services.Payments;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace EduHub.Tests.Unit.Payments;

public class StripeOptionsValidatorTests
{
    private const string TestSecret = "sk_test_unit";
    private const string TestWebhook = "whsec_unit";
    private const string TestUrl = "https://eduhub.test";

    private static IHostEnvironment Env(string name)
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName = name;
        return env;
    }

    private static StripeOptions Valid() => new()
    {
        Enabled = true,
        SecretKey = TestSecret,
        WebhookSecret = TestWebhook,
        PublicBaseUrl = TestUrl,
    };

    [Fact]
    public void Disabled_configuration_with_empty_values_is_valid()
    {
        var result = new StripeOptionsValidator(Env("Production")).Validate(null, new StripeOptions());
        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Valid_test_configuration_succeeds()
    {
        var result = new StripeOptionsValidator(Env("Production")).Validate(null, Valid());
        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("sk_live_abc")]
    [InlineData("")]
    [InlineData("pk_test_abc")]
    public void Enabled_rejects_non_test_secret_keys(string secret)
    {
        var options = Valid();
        options.SecretKey = secret;
        Assert.False(new StripeOptionsValidator(Env("Production")).Validate(null, options).Succeeded);
    }

    [Fact]
    public void Enabled_accepts_restricted_test_key()
    {
        var options = Valid();
        options.SecretKey = "rk_test_abc";
        Assert.True(new StripeOptionsValidator(Env("Production")).Validate(null, options).Succeeded);
    }

    [Fact]
    public void Enabled_requires_whsec_webhook_secret()
    {
        var options = Valid();
        options.WebhookSecret = "not-a-secret";
        Assert.False(new StripeOptionsValidator(Env("Production")).Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData("http://eduhub.test")]
    [InlineData("eduhub.test")]
    [InlineData("")]
    public void Enabled_requires_absolute_https_base_url(string url)
    {
        var options = Valid();
        options.PublicBaseUrl = url;
        Assert.False(new StripeOptionsValidator(Env("Production")).Validate(null, options).Succeeded);
    }

    [Fact]
    public void Api_version_mismatch_override_is_rejected_outside_development()
    {
        var options = Valid();
        options.AllowApiVersionMismatch = true;
        Assert.False(new StripeOptionsValidator(Env("Production")).Validate(null, options).Succeeded);
        Assert.True(new StripeOptionsValidator(Env("Development")).Validate(null, options).Succeeded);
    }
}

public class StripeWebhookSignatureTests
{
    private const string Secret = "whsec_unit_test_secret";

    private static StripePaymentGateway Gateway(bool allowMismatch = false) =>
        new(Options.Create(new StripeOptions
        {
            Enabled = true,
            SecretKey = "sk_test_unit",
            WebhookSecret = Secret,
            PublicBaseUrl = "https://eduhub.test",
            AllowApiVersionMismatch = allowMismatch,
        }));

    // The SDK's pinned version: events for any other version are rejected unless the dev-only override is set.
    private static string PinnedApiVersion => Stripe.StripeConfiguration.ApiVersion;

    private static string SessionEventJson(long amount = 1000, string currency = "usd", string paymentStatus = "paid", string? apiVersion = null, bool livemode = false) =>
        "{" +
        "\"id\":\"evt_test_1\",\"object\":\"event\",\"api_version\":\"" + (apiVersion ?? PinnedApiVersion) + "\",\"created\":1700000000," +
        "\"livemode\":" + (livemode ? "true" : "false") + ",\"pending_webhooks\":1," +
        "\"request\":{\"id\":null,\"idempotency_key\":null}," +
        "\"type\":\"checkout.session.completed\"," +
        "\"data\":{\"object\":{" +
        "\"id\":\"cs_test_1\",\"object\":\"checkout.session\",\"payment_intent\":\"pi_test_1\"," +
        "\"amount_total\":" + amount + ",\"currency\":\"" + currency + "\",\"payment_status\":\"" + paymentStatus + "\"}}}";

    private static string Sign(string payload, long timestamp, string secret = Secret)
    {
        var signed = Encoding.UTF8.GetBytes($"{timestamp}.{payload}");
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), signed);
        return $"t={timestamp},v1={Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    [Fact]
    public void Correctly_signed_paid_session_maps_to_provider_event()
    {
        var payload = SessionEventJson();
        var evt = Gateway().VerifyWebhook(payload, Sign(payload, Now()));

        Assert.Equal("evt_test_1", evt.EventId);
        Assert.Equal("checkout.session.completed", evt.EventType);
        Assert.Equal("cs_test_1", evt.SessionId);
        Assert.Equal("pi_test_1", evt.PaymentIntentId);
        Assert.Equal(1000L, evt.AmountTotalMinor);
        Assert.Equal("USD", evt.Currency);
        Assert.True(evt.IsPaid);
    }

    [Fact]
    public void Unpaid_session_is_reported_as_not_paid()
    {
        var payload = SessionEventJson(paymentStatus: "unpaid");
        var evt = Gateway().VerifyWebhook(payload, Sign(payload, Now()));
        Assert.False(evt.IsPaid);
    }

    [Fact]
    public void Tampered_body_is_rejected()
    {
        var payload = SessionEventJson(amount: 1000);
        var header = Sign(payload, Now());
        var tampered = SessionEventJson(amount: 1);

        Assert.Throws<PaymentWebhookRejectedException>(() => Gateway().VerifyWebhook(tampered, header));
    }

    [Fact]
    public void Signature_from_wrong_secret_is_rejected()
    {
        var payload = SessionEventJson();
        var header = Sign(payload, Now(), secret: "whsec_someone_else");

        Assert.Throws<PaymentWebhookRejectedException>(() => Gateway().VerifyWebhook(payload, header));
    }

    [Fact]
    public void Stale_timestamp_outside_tolerance_is_rejected()
    {
        var payload = SessionEventJson();
        var header = Sign(payload, Now() - 3600);

        Assert.Throws<PaymentWebhookRejectedException>(() => Gateway().VerifyWebhook(payload, header));
    }

    [Fact]
    public void Missing_signature_header_is_rejected()
    {
        Assert.Throws<PaymentWebhookRejectedException>(() => Gateway().VerifyWebhook(SessionEventJson(), string.Empty));
    }

    [Fact]
    public void Live_mode_event_is_rejected()
    {
        var payload = SessionEventJson(livemode: true);
        Assert.Throws<PaymentWebhookRejectedException>(() => Gateway().VerifyWebhook(payload, Sign(payload, Now())));
    }

    [Fact]
    public void Api_version_mismatch_is_rejected_by_default()
    {
        var payload = SessionEventJson(apiVersion: "1999-01-01.old");
        Assert.Throws<PaymentWebhookRejectedException>(() => Gateway().VerifyWebhook(payload, Sign(payload, Now())));
    }

    [Fact]
    public void Api_version_mismatch_is_accepted_only_when_override_is_enabled()
    {
        var payload = SessionEventJson(apiVersion: "1999-01-01.old");
        var evt = Gateway(allowMismatch: true).VerifyWebhook(payload, Sign(payload, Now()));
        Assert.Equal("cs_test_1", evt.SessionId);
    }
}

public class SqlErrorsTests
{
    [Theory]
    [InlineData(2601, true)]
    [InlineData(2627, true)]
    [InlineData(547, false)]
    [InlineData(2628, false)]
    public void IsUniqueNumber_recognises_only_unique_violations(int number, bool expected) =>
        Assert.Equal(expected, SqlErrors.IsUniqueNumber(number));

    [Fact]
    public void Non_sql_exception_is_not_a_unique_violation() =>
        Assert.False(SqlErrors.IsUniqueViolation(new InvalidOperationException("x")));
}

public class OutcomeClassificationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(409)]
    [InlineData(500)]
    [InlineData(503)]
    public void No_response_conflict_or_server_error_is_outcome_unknown(int status) =>
        Assert.True(StripePaymentGateway.IsOutcomeUnknown((System.Net.HttpStatusCode)status));

    [Theory]
    [InlineData(400)]
    [InlineData(402)]
    [InlineData(429)]
    public void Definite_rejection_or_rate_limit_is_not_outcome_unknown(int status) =>
        Assert.False(StripePaymentGateway.IsOutcomeUnknown((System.Net.HttpStatusCode)status));
}

public class CurrencyMinorUnitTests
{
    [Theory]
    [InlineData(10.00, 1000L)]
    [InlineData(0.50, 50L)]
    [InlineData(0.01, 1L)]
    [InlineData(1234.56, 123456L)]
    public void ToMinorUnits_converts_usd_with_two_decimal_places(double amount, long expected) =>
        Assert.Equal(expected, CurrencyRules.ToMinorUnits((decimal)amount, "USD"));

    [Fact]
    public void ToMinorUnits_rejects_precision_finer_than_the_minor_unit()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CurrencyRules.ToMinorUnits(10.005m, "USD"));
    }

    [Fact]
    public void FromMinorUnits_round_trips_usd()
    {
        Assert.Equal(12.34m, CurrencyRules.FromMinorUnits(1234L, "USD"));
    }
}
