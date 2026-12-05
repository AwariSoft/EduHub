using EduHub.Services.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Admin.Controllers;

public sealed class WorkspaceSearchController(CategoryAdminService categories) : AdminAreaController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, CancellationToken ct)
    {
        q = (q ?? "").Trim();
        if (q.Length > 120) q = q[..120];
        ViewData["Search"] = q;
        return View(q.Length == 0 ? Array.Empty<CategoryAdminItem>() : await categories.ListAsync(q, ct));
    }
}
