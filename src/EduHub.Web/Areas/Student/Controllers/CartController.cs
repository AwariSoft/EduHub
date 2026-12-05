using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using EduHub.Services.Exceptions;
using EduHub.Web.ViewModels.Commerce;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace EduHub.Web.Areas.Student.Controllers;

[Route("cart")]
public class CartController : StudentAreaController
{
    private readonly ICartService _cart;
    private readonly ICurrentUser _me;
    private readonly string _currency;

    public CartController(ICartService cart, ICurrentUser me, IOptions<CommerceOptions> options)
    {
        _cart = cart;
        _me = me;
        _currency = options.Value.Currency;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index([FromServices] EduHub.Services.Catalog.IPublicCatalogService catalog, CancellationToken ct)
    {
        var quote = await _cart.GetQuoteAsync(_me.UserId!.Value, ct);
        var cards = new Dictionary<int, EduHub.Services.Catalog.PublicCourseCard>();
        foreach (var line in quote.Lines.Where(l => l.IsAvailable).Take(8))
        {
            var detail = await catalog.GetAsync(line.CourseId, null, ct);
            if (detail is not null) cards[line.CourseId] = detail.Course;
        }
        ViewData["CartCourseCards"] = cards;
        return View(new CartPageViewModel(quote, _currency));
    }

    [HttpPost("add")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int courseId, CancellationToken ct)
    {
        try
        {
            await _cart.AddCourseAsync(_me.UserId!.Value, courseId, ct);
            TempData["Success"] = "Course added to your cart.";
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (ForbiddenException ex)
        {
            TempData["Error"] = ex.Message;
        }
        catch (ConflictException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index), "Cart", new { area = "Student" });
    }

    [HttpPost("remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int courseId, CancellationToken ct)
    {
        await _cart.RemoveCourseAsync(_me.UserId!.Value, courseId, ct);
        TempData["Success"] = "Course removed from your cart.";
        return RedirectToAction(nameof(Index), "Cart", new { area = "Student" });
    }

    [HttpPost("coupon")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyCoupon(string? code, CancellationToken ct)
    {
        var result = await _cart.ApplyCouponAsync(_me.UserId!.Value, code, ct);
        if (result.Succeeded)
            TempData["Success"] = "Coupon applied.";
        else
            TempData["Error"] = result.Error ?? "This coupon could not be applied.";
        return RedirectToAction(nameof(Index), "Cart", new { area = "Student" });
    }

    [HttpPost("coupon/remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveCoupon(CancellationToken ct)
    {
        await _cart.RemoveCouponAsync(_me.UserId!.Value, ct);
        TempData["Success"] = "Coupon removed.";
        return RedirectToAction(nameof(Index), "Cart", new { area = "Student" });
    }
}
