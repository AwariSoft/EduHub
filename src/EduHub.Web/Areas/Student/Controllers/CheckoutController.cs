using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using EduHub.Services.Exceptions;
using EduHub.Services.Payments;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Student.Controllers;

[Route("checkout")]
public class CheckoutController : StudentAreaController
{
    private readonly IPaymentCheckoutService _checkout;
    private readonly IOrderService _orders;
    private readonly ICurrentUser _me;

    public CheckoutController(IPaymentCheckoutService checkout, IOrderService orders, ICurrentUser me)
    {
        _checkout = checkout;
        _orders = orders;
        _me = me;
    }

    /// <summary>Starts checkout. The cart is kept until the order is Paid (FR-PAY-09).</summary>
    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(CancellationToken ct)
    {
        CheckoutStartResult result;
        try
        {
            result = await _checkout.StartCheckoutAsync(_me.UserId!.Value, ct);
        }
        catch (ConflictException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction("Index", "Cart", new { area = "Student" });
        }

        if (result.Error is not null || result.OrderId is null)
        {
            TempData["Error"] = result.Error ?? "Checkout could not be started. Please try again.";
            return RedirectToAction("Index", "Cart", new { area = "Student" });
        }

        if (result.CheckoutUrl is not null)
        {
            // 303 so the browser follows with GET to the Stripe-hosted page.
            Response.Headers.Location = result.CheckoutUrl;
            return StatusCode(StatusCodes.Status303SeeOther);
        }

        return RedirectToAction(nameof(Success), new { order = result.OrderId });
    }

    [HttpGet("success")]
    public async Task<IActionResult> Success(int order, CancellationToken ct)
    {
        var snapshot = await _orders.GetOwnedStatusAsync(_me.UserId!.Value, order, ct);
        return snapshot is null ? NotFound() : View(snapshot);
    }

    [HttpGet("cancel")]
    public async Task<IActionResult> Cancel(int order, CancellationToken ct)
    {
        var snapshot = await _orders.GetOwnedStatusAsync(_me.UserId!.Value, order, ct);
        return snapshot is null ? NotFound() : View(snapshot);
    }
}
