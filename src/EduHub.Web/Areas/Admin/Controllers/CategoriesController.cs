using EduHub.Services.Catalog;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Web.Areas.Admin.Controllers;

public sealed class CategoriesController(CategoryAdminService categories) : AdminAreaController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, CancellationToken ct)
    {
        ViewData["Search"] = q;
        ViewData["Parents"] = await categories.ListAsync(null,ct);
        return View(await categories.ListAsync(q, ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(int id, string? name, string? slug, CancellationToken ct, int? parentId = null)
    {
        if (!ModelState.IsValid) return BadRequest();
        var error = id < 0 ? "Invalid category." : await categories.SaveAsync(id, name, slug, ct, parentId);
        TempData[error == null ? "Success" : "Error"] = error ?? "Category saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddStarter(CancellationToken ct)
    {
        try { TempData["Success"] = $"Added {await categories.AddStarterAsync(ct)} missing starter categories."; }
        catch (DbUpdateException) { TempData["Error"] = "Categories changed or could not be saved. Refresh and retry."; }
        return RedirectToAction(nameof(Index));
    }
}
