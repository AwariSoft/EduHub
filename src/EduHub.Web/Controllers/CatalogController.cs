using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Services.Catalog;
using EduHub.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Controllers;

[AllowAnonymous]
[Route("courses")]
public sealed class CatalogController(IPublicCatalogService catalog, ICurrentUser current, EduHub.Services.Reviews.ReviewService reviews) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, int? categoryId, int? instructorId, CourseLevel? level,
        string? price, string? sort, int page = 1, CancellationToken ct = default) =>
        View(await catalog.BrowseAsync(new(q, categoryId, instructorId, level, price, sort, page), ct));

    [HttpGet("{id:int}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Details(int id, CancellationToken ct, int reviewPage = 1, string? reviewSort = null)
    {
        var studentId = current.IsAuthenticated && User.IsInRole(Roles.Student) ? current.UserId : null;
        var result = await catalog.GetAsync(id, studentId, ct);
        if (result is null) return NotFound();
        ViewData["Reviews"] = await reviews.ReadAsync(id,current.UserId,reviewPage,reviewSort,ct);
        return View(result);
    }
}
