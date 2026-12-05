using EduHub.Services.Paths;
using Microsoft.AspNetCore.Mvc;
namespace EduHub.Web.Areas.Admin.Controllers;
public sealed class LearningPathsController(LearningPathService paths) : AdminAreaController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await paths.AdminListAsync(ct));
    [HttpGet]
    public async Task<IActionResult> Edit(int id=0,CancellationToken ct=default)
    {
        var model = await paths.EditAsync(id,ct);
        if(model is null) return NotFound();
        ViewData["Courses"] = await paths.ChoicesAsync(ct);
        return View(model);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(PathEdit model,CancellationToken ct)
    {
        if(ModelState.IsValid)
        {
            var error=await paths.SaveAsync(model,ct);
            if(error is null) { TempData["Success"]="Learning path saved."; return RedirectToAction(nameof(Index)); }
            ModelState.AddModelError("",error);
        }
        ViewData["Courses"] = await paths.ChoicesAsync(ct);
        return View(model);
    }
}
