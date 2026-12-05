using System.Security.Cryptography;
using System.Text;
using EduHub.Services.Commerce;
using EduHub.Services.Common;
using EduHub.Services.Payments;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduHub.Tests.Unit.Payments;

public class StripeRefundMappingUnitTests
{
    private const string Secret = "whsec_unit_refund_secret";

    private static StripePaymentGateway Gateway() =>
        new(Options.Create(new StripeOptions
        {
            Enabled = true,
            SecretKey = "sk_test_unit",
            WebhookSecret = Secret,
            PublicBaseUrl = "https://eduhub.test",
        }));

    private static string RefundEventJson(long amount = 300, string currency = "usd", string status = "succeeded") =>
        "{" +
        "\"id\":\"evt_refund_1\",\"object\":\"event\",\"api_version\":\"" + Stripe.StripeConfiguration.ApiVersion + "\",\"created\":1700000000," +
        "\"livemode\":false,\"pending_webhooks\":1," +
        "\"request\":{\"id\":null,\"idempotency_key\":null}," +
        "\"type\":\"refund.updated\"," +
        "\"data\":{\"object\":{" +
        "\"id\":\"re_1\",\"object\":\"refund\",\"amount\":" + amount + ",\"currency\":\"" + currency + "\"," +
        "\"payment_intent\":\"pi_1\",\"status\":\"" + status + "\"}}}";

    private static string Sign(string payload, long timestamp)
    {
        var signed = Encoding.UTF8.GetBytes($"{timestamp}.{payload}");
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), signed);
        return $"t={timestamp},v1={Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    [Fact]
    public void Refund_event_maps_amount_status_and_payment_intent_without_marking_it_paid()
    {
        var payload = RefundEventJson();
        var evt = Gateway().VerifyWebhook(payload, Sign(payload, DateTimeOffset.UtcNow.ToUnixTimeSeconds()));

        Assert.Equal("evt_refund_1", evt.EventId);
        Assert.Equal("refund.updated", evt.EventType);
        Assert.Null(evt.SessionId);
        Assert.Equal("pi_1", evt.PaymentIntentId);
        Assert.Equal(300L, evt.AmountTotalMinor);
        Assert.Equal("USD", evt.Currency);
        Assert.False(evt.IsPaid);
        Assert.Equal("re_1", evt.RefundId);
        Assert.Equal(300L, evt.RefundAmountMinor);
        Assert.Equal("succeeded", evt.RefundStatus);
    }

    [Fact]
    public void Failed_refund_keeps_its_status_for_the_service_to_ignore()
    {
        var payload = RefundEventJson(status: "failed");
        var evt = Gateway().VerifyWebhook(payload, Sign(payload, DateTimeOffset.UtcNow.ToUnixTimeSeconds()));

        Assert.Equal("failed", evt.RefundStatus);
    }

    [Fact]
    public void Refund_event_with_a_bad_signature_is_rejected()
    {
        var payload = RefundEventJson();
        var header = Sign(payload, DateTimeOffset.UtcNow.ToUnixTimeSeconds()).Replace("v1=", "v1=00");

        Assert.Throws<PaymentWebhookRejectedException>(() => Gateway().VerifyWebhook(payload, header));
    }
}
