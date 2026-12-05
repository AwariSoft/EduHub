using System.Text;
using EduHub.Services.Payments;
using EduHub.Web.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Xunit;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>Maps webhook outcomes and failures to HTTP responses (ADR-0009).</summary>
public sealed class StripeWebhookControllerTests
{
    private sealed class FakeWebhooks(Func<Exception?>? fail = null, WebhookOutcome outcome = WebhookOutcome.Processed) : IPaymentWebhookService
    {
        public int Calls { get; private set; }

        public Task<WebhookOutcome> HandleAsync(string rawBody, string signatureHeader, CancellationToken ct = default)
        {
            Calls++;
            var ex = fail?.Invoke();
            if (ex is not null)
                throw ex;
            return Task.FromResult(outcome);
        }
    }

    private static async Task<int> StatusAsync(IPaymentWebhookService service, long? contentLength = null, int bodyBytes = 2)
    {
        var http = new DefaultHttpContext();
        var body = new byte[bodyBytes];
        Array.Fill(body, (byte)'{');
        http.Request.Body = new MemoryStream(body);
        if (contentLength is not null)
            http.Request.ContentLength = contentLength;
        http.Request.Headers["Stripe-Signature"] = "t=1,v1=abc";

        var controller = new StripeWebhookController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
        var result = await controller.Receive(CancellationToken.None);
        return Assert.IsAssignableFrom<IStatusCodeActionResult>(result).StatusCode
            ?? throw new InvalidOperationException("Result has no status code.");
    }

    [Fact]
    public async Task Processed_event_returns_200()
        => Assert.Equal(200, await StatusAsync(new FakeWebhooks(outcome: WebhookOutcome.Processed)));

    [Fact]
    public async Task Duplicate_event_returns_200_so_stripe_stops_retrying()
        => Assert.Equal(200, await StatusAsync(new FakeWebhooks(outcome: WebhookOutcome.Duplicate)));

    [Fact]
    public async Task Event_already_in_progress_returns_503_not_409()
        => Assert.Equal(503, await StatusAsync(new FakeWebhooks(outcome: WebhookOutcome.InProgress)));

    [Fact]
    public async Task Rejected_signature_returns_400()
    {
        var service = new FakeWebhooks(() => new PaymentWebhookRejectedException("bad signature"));
        Assert.Equal(400, await StatusAsync(service));
    }

    [Fact]
    public async Task Deferred_refund_returns_409_for_stripe_retry()
    {
        var service = new FakeWebhooks(() => new PaymentEventDeferredException("payment not settled"));
        Assert.Equal(409, await StatusAsync(service));
    }

    [Fact]
    public async Task Unexpected_failure_is_not_mapped_and_propagates()
    {
        var service = new FakeWebhooks(() => new InvalidOperationException("boom"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => StatusAsync(service));
    }

    [Fact]
    public async Task Declared_oversize_body_returns_413_before_reading()
    {
        var service = new FakeWebhooks();
        Assert.Equal(413, await StatusAsync(service, contentLength: 256 * 1024 + 1));
        Assert.Equal(0, service.Calls);
    }

    [Fact]
    public async Task Undeclared_oversize_body_returns_413_while_streaming()
    {
        var service = new FakeWebhooks();
        Assert.Equal(413, await StatusAsync(service, bodyBytes: 256 * 1024 + 1));
        Assert.Equal(0, service.Calls);
    }
}
