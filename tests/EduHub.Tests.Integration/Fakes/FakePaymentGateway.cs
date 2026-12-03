using EduHub.Services.Payments;

namespace EduHub.Tests.Integration.Fakes;

/// <summary>
/// Stripe stand-in for web tests. Never calls Stripe. Set <see cref="FailCheckout"/> to simulate
/// a session the provider definitely rejected (no session was created).
/// </summary>
public sealed class FakePaymentGateway : IPaymentGateway
{
    public bool FailCheckout { get; set; }

    public Task<CheckoutSession> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken ct = default)
    {
        if (FailCheckout)
        {
            throw new PaymentGatewayException("Fake provider rejected the checkout session.");
        }

        return Task.FromResult(new CheckoutSession(
            "cs_fake_" + request.OrderId,
            "https://checkout.test/" + request.OrderId,
            request.ExpiresAtUtc));
    }

    public Task ExpireSessionAsync(string sessionId, CancellationToken ct = default) => Task.CompletedTask;

    public PaymentProviderEvent VerifyWebhook(string rawBody, string signatureHeader) =>
        throw new NotSupportedException("Webhook verification is covered by the payment slice tests.");

    public Task<ProviderRefund> GetRefundAsync(string refundId, CancellationToken ct = default) =>
        throw new NotSupportedException("Refund lookups are covered by the payment slice tests.");

    public Task<ProviderPaymentIntent> GetPaymentIntentAsync(string paymentIntentId, CancellationToken ct = default) =>
        throw new NotSupportedException("Payment intent lookups are covered by the payment slice tests.");
}
