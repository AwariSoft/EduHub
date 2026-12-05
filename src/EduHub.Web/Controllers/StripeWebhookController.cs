using System.Text;
using EduHub.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Controllers;

[AllowAnonymous]
[IgnoreAntiforgeryToken]
public class StripeWebhookController(IPaymentWebhookService webhooks) : Controller
{
    // Stripe events are small; anything larger is not a legitimate event and is refused before parsing.
    private const int MaxBodyBytes = 256 * 1024;

    [HttpPost("webhooks/stripe")]
    public async Task<IActionResult> Receive(CancellationToken ct)
    {
        if (Request.ContentLength is > MaxBodyBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge);

        // Read the exact bytes Stripe signed; the signature is computed over the raw body, never a re-serialised one.
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await Request.Body.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxBodyBytes)
                return StatusCode(StatusCodes.Status413PayloadTooLarge);
            buffer.Write(chunk, 0, read);
        }
        var rawBody = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);

        try
        {
            var outcome = await webhooks.HandleAsync(rawBody, Request.Headers["Stripe-Signature"].ToString(), ct);
            // Another delivery of this event is still in progress. 503 asks Stripe to retry; 409 is reserved for deferred refunds.
            return outcome == WebhookOutcome.InProgress ? StatusCode(StatusCodes.Status503ServiceUnavailable) : Ok();
        }
        catch (PaymentWebhookRejectedException)
        {
            return BadRequest();
        }
        catch (PaymentEventDeferredException)
        {
            // The payment is not settled yet. The event was rolled back, so Stripe retries it.
            return StatusCode(StatusCodes.Status409Conflict);
        }
    }
}
