using EduHub.Services.Catalog;
using EduHub.Web.ViewModels.Home;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Controllers;

[AllowAnonymous]
public class HomeController(ILandingCatalogService catalog, IWebHostEnvironment environment) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, int? categoryId, bool freeOnly = false, int page = 1,
        bool designPreview = false, CancellationToken ct = default)
    {
        // Never publish the concept's fictional data as real data. Preview is local Development only.
        var preview = designPreview && environment.IsDevelopment();
        if (preview) Response.Headers["Cache-Control"] = "no-store";
        var data = preview ? LandingCatalogDto.Empty : await catalog.GetAsync(q, categoryId, freeOnly, page, ct);
        return View(new LandingPageViewModel(data, preview));
    }

    [Route("Home/Error")]
    public IActionResult Error() => View();
}
