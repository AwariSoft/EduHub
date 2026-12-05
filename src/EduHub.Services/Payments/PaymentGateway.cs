namespace EduHub.Services.Payments;

/// <summary>Stripe-free checkout request. Amounts are already server-calculated and in minor units.</summary>
public sealed record CheckoutSessionRequest(
    int OrderId,
    string Currency,
    DateTime ExpiresAtUtc,
    IReadOnlyList<CheckoutSessionLine> Lines,
    string SuccessUrl,
    string CancelUrl);

public sealed record CheckoutSessionLine(string Title, long AmountMinor);

public sealed record CheckoutSession(string SessionId, string Url, DateTime ExpiresAtUtc);

/// <summary>
/// A verified payment-provider event, mapped to plain values so no caller depends on the Stripe SDK.
/// OrderId is the order the session was created for (metadata order_id), used to adopt a paid session whose persist failed.
/// The Refund* fields are set only for refund events (refund.updated).
/// </summary>
public sealed record PaymentProviderEvent(
    string EventId,
    string EventType,
    string? SessionId,
    string? PaymentIntentId,
    long? AmountTotalMinor,
    string? Currency,
    bool IsPaid,
    int? OrderId = null,
    string? RefundId = null,
    long? RefundAmountMinor = null,
    string? RefundStatus = null);

/// <summary>
/// Raised when a verified event cannot be applied yet, for example a refund for a payment whose order is not Paid yet.
/// The webhook transaction is rolled back and the endpoint answers 409 so Stripe redelivers the event later.
/// </summary>
public sealed class PaymentEventDeferredException(string message) : Exception(message);

/// <summary>Provider operations used by checkout and webhook processing. The only implementation that touches Stripe is StripePaymentGateway.</summary>
public interface IPaymentGateway
{
    /// <summary>Creates a hosted Checkout Session. Retries reuse one idempotency key derived from the order.</summary>
    Task<CheckoutSession> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken ct = default);

    /// <summary>Expires an open session so the customer cannot pay it. Already-expired sessions are not an error.</summary>
    Task ExpireSessionAsync(string sessionId, CancellationToken ct = default);

    /// <summary>Verifies the signature over the raw body and maps the event. Throws <see cref="PaymentWebhookRejectedException"/> on any failure.</summary>
    PaymentProviderEvent VerifyWebhook(string rawBody, string signatureHeader);

    /// <summary>Fetches a refund from Stripe. Used by recovery, never to decide money state without the stored Status.</summary>
    Task<ProviderRefund> GetRefundAsync(string refundId, CancellationToken ct = default);

    /// <summary>Fetches a payment intent and the amount refunded on its latest charge, for reconciling duplicate payments.</summary>
    Task<ProviderPaymentIntent> GetPaymentIntentAsync(string paymentIntentId, CancellationToken ct = default);
}

/// <summary>A Stripe refund as read back from the API. Status is Stripe's value (succeeded, pending, failed, canceled).</summary>
public sealed record ProviderRefund(string RefundId, string? PaymentIntentId, long AmountMinor, string Currency, string Status);

/// <summary>Amounts Stripe holds for a payment intent. AmountRefundedMinor is the refunded total on its latest charge.</summary>
public sealed record ProviderPaymentIntent(string PaymentIntentId, long AmountReceivedMinor, long AmountRefundedMinor, string Currency);

/// <summary>
/// Raised when the provider could not be reached or returned a transient error after retries. Carries no provider detail for display.
/// OutcomeUnknown is true when the request may have reached the provider (no response, timeout, 5xx, 409), so a session may exist.
/// It is false when the provider definitely did not create anything (a 4xx rejection or rate limit).
/// </summary>
public sealed class PaymentGatewayException(string message, Exception? inner = null, bool outcomeUnknown = false) : Exception(message, inner)
{
    public bool OutcomeUnknown { get; } = outcomeUnknown;
}

/// <summary>Raised when a webhook fails signature or payload verification. Maps to HTTP 400.</summary>
public sealed class PaymentWebhookRejectedException(string message, Exception? inner = null) : Exception(message, inner);
