using System.Net;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace EduHub.Services.Payments;

/// <summary>Only class that references the Stripe SDK. Test mode only, pinned API version, retries reuse idempotency keys.</summary>
public sealed class StripePaymentGateway(IOptions<StripeOptions> options) : IPaymentGateway
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(250);

    private readonly StripeOptions _options = options.Value;

    public async Task<CheckoutSession> CreateCheckoutSessionAsync(CheckoutSessionRequest request, CancellationToken ct = default)
    {
        var createOptions = new SessionCreateOptions
        {
            Mode = "payment",
            AllowedPaymentMethodTypes = ["card"],
            ClientReferenceId = request.OrderId.ToString(),
            SuccessUrl = request.SuccessUrl,
            CancelUrl = request.CancelUrl,
            ExpiresAt = request.ExpiresAtUtc,
            Metadata = new Dictionary<string, string> { ["order_id"] = request.OrderId.ToString() },
            LineItems = request.Lines.Select(line => new SessionLineItemOptions
            {
                Quantity = 1,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = request.Currency.ToLowerInvariant(),
                    UnitAmount = line.AmountMinor,
                    ProductData = new SessionLineItemPriceDataProductDataOptions { Name = line.Title },
                },
            }).ToList(),
        };

        // Same key on every attempt: if an earlier attempt reached Stripe, Stripe returns that session instead of creating another.
        var requestOptions = RequestOptionsFor($"eduhub-checkout-{request.OrderId}");

        var session = await WithRetryAsync(
            token => new SessionService().CreateAsync(createOptions, requestOptions, token),
            ct);

        return new CheckoutSession(session.Id, session.Url, request.ExpiresAtUtc);
    }

    public async Task ExpireSessionAsync(string sessionId, CancellationToken ct = default)
    {
        try
        {
            await WithRetryAsync(
                token => new SessionService().ExpireAsync(sessionId, new SessionExpireOptions(), RequestOptionsFor(null), token),
                ct);
        }
        catch (PaymentGatewayException ex) when (ex.InnerException is StripeException { HttpStatusCode: HttpStatusCode.BadRequest })
        {
            // Stripe rejects expiry of a session that is already complete or expired. The webhook decides which, so this is not an error here.
        }
    }

    public PaymentProviderEvent VerifyWebhook(string rawBody, string signatureHeader)
    {
        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(
                rawBody,
                signatureHeader,
                _options.WebhookSecret,
                tolerance: 300,
                throwOnApiVersionMismatch: !_options.AllowApiVersionMismatch);
        }
        catch (Exception ex) when (ex is StripeException or ArgumentException or FormatException)
        {
            throw new PaymentWebhookRejectedException("Webhook signature or payload verification failed.", ex);
        }

        if (stripeEvent.Livemode)
            throw new PaymentWebhookRejectedException("Live-mode webhook events are not accepted by this build.");

        if (stripeEvent.Data.Object is Refund refund)
        {
            return new PaymentProviderEvent(
                EventId: stripeEvent.Id,
                EventType: stripeEvent.Type,
                SessionId: null,
                PaymentIntentId: refund.PaymentIntentId,
                AmountTotalMinor: refund.Amount,
                Currency: refund.Currency?.ToUpperInvariant(),
                IsPaid: false,
                RefundId: refund.Id,
                RefundAmountMinor: refund.Amount,
                RefundStatus: refund.Status);
        }

        var session = stripeEvent.Data.Object as Session;
        return new PaymentProviderEvent(
            EventId: stripeEvent.Id,
            EventType: stripeEvent.Type,
            SessionId: session?.Id,
            PaymentIntentId: session?.PaymentIntentId,
            AmountTotalMinor: session?.AmountTotal,
            Currency: session?.Currency?.ToUpperInvariant(),
            IsPaid: session?.PaymentStatus == "paid",
            OrderId: ParseOrderId(session));
    }

    public async Task<ProviderRefund> GetRefundAsync(string refundId, CancellationToken ct = default)
    {
        var refund = await WithRetryAsync(
            token => new RefundService().GetAsync(refundId, null, RequestOptionsFor(null), token),
            ct);

        return new ProviderRefund(refund.Id, refund.PaymentIntentId, refund.Amount, refund.Currency.ToUpperInvariant(), refund.Status);
    }

    public async Task<ProviderPaymentIntent> GetPaymentIntentAsync(string paymentIntentId, CancellationToken ct = default)
    {
        var intent = await WithRetryAsync(
            token => new PaymentIntentService().GetAsync(paymentIntentId, null, RequestOptionsFor(null), token),
            ct);

        // Refunds are recorded on the charge, not the intent. A payment with no charge has nothing refunded.
        long refunded = 0;
        if (intent.LatestChargeId is not null)
        {
            var charge = await WithRetryAsync(
                token => new ChargeService().GetAsync(intent.LatestChargeId, null, RequestOptionsFor(null), token),
                ct);
            refunded = charge.AmountRefunded;
        }

        return new ProviderPaymentIntent(intent.Id, intent.AmountReceived, refunded, intent.Currency.ToUpperInvariant());
    }

    private static int? ParseOrderId(Session? session)
    {
        if (session is null) return null;
        var raw = session.Metadata is not null && session.Metadata.TryGetValue("order_id", out var meta) ? meta : session.ClientReferenceId;
        return int.TryParse(raw, out var id) && id > 0 ? id : null;
    }

    /// <summary>
    /// True when a create request may have reached Stripe, so a Checkout Session could exist: no response (0), 409 (request still in progress), or 5xx.
    /// A 4xx rejection or a 429 means nothing was created.
    /// </summary>
    public static bool IsOutcomeUnknown(HttpStatusCode status) =>
        (int)status is 0 or (int)HttpStatusCode.Conflict || (int)status >= 500;

    private RequestOptions RequestOptionsFor(string? idempotencyKey) => new()
    {
        ApiKey = _options.SecretKey,
        IdempotencyKey = idempotencyKey,
    };

    /// <summary>
    /// Retries transient failures (no response, timeout, 409, 429, 5xx) with the same idempotency key, so a retry cannot create a second session.
    /// Exhausted retries throw PaymentGatewayException; OutcomeUnknown tells the caller whether a session may already exist.
    /// Caller cancellation is never retried and is not converted.
    /// </summary>
    private static async Task<T> WithRetryAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await call(ct);
            }
            catch (Exception ex) when (IsRetryable(ex, ct) && attempt < MaxAttempts)
            {
                await Task.Delay(RetryDelay * attempt, ct);
            }
            catch (Exception ex) when (IsRetryable(ex, ct))
            {
                var unknown = ex is not StripeException s || IsOutcomeUnknown(s.HttpStatusCode);
                throw new PaymentGatewayException("The payment provider is temporarily unavailable. Please try again.", ex, unknown);
            }
            catch (StripeException ex)
            {
                throw new PaymentGatewayException("The payment provider rejected the request.", ex);
            }
        }
    }

    private static bool IsRetryable(Exception ex, CancellationToken ct) => ex switch
    {
        StripeException s => (int)s.HttpStatusCode is 0 or (int)HttpStatusCode.Conflict or (int)HttpStatusCode.TooManyRequests || (int)s.HttpStatusCode >= 500,
        HttpRequestException => true,
        TaskCanceledException => !ct.IsCancellationRequested,
        _ => false,
    };
}
