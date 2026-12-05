using EduHub.Services.Abstractions;
using EduHub.Services.Common;
using EduHub.Services.Commerce;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Student.Controllers;

[Route("orders")]
public class OrdersController : StudentAreaController
{
    private readonly IOrderService _orders;
    private readonly ICurrentUser _me;

    public OrdersController(IOrderService orders, ICurrentUser me)
    {
        _orders = orders;
        _me = me;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var result = await _orders.ListOwnedOrdersAsync(_me.UserId!.Value, page, Paging.DefaultPageSize, ct);
        return View(result);
    }

    [HttpGet("{receipt}")]
    public async Task<IActionResult> Receipt(string receipt, CancellationToken ct)
    {
        var userId = _me.UserId!.Value;
        var orderId = await _orders.FindOwnedOrderIdAsync(userId, receipt, ct);
        if (orderId is null) return NotFound();

        var order = await _orders.GetOwnedReceiptAsync(userId, orderId.Value, ct);
        return order is null ? NotFound() : View(order);
    }

    /// <summary>Polled by the checkout status page. Ownership-checked; never cached.</summary>
    [HttpGet("{receipt}/status")]
    public async Task<IActionResult> Status(string receipt, CancellationToken ct)
    {
        var userId = _me.UserId!.Value;
        var orderId = await _orders.FindOwnedOrderIdAsync(userId, receipt, ct);
        if (orderId is null) return NotFound();

        var snapshot = await _orders.GetOwnedStatusAsync(userId, orderId.Value, ct);
        if (snapshot is null) return NotFound();

        Response.Headers.CacheControl = "no-store";
        return Json(new { status = snapshot.Status.ToString(), refundedTotal = snapshot.RefundedTotal });
    }
}
