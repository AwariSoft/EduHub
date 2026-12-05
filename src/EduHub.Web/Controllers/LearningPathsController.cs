using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Services.Paths;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Controllers;
[Route("learning-paths")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LearningPathsController(LearningPathService paths, ICurrentUser current) : Controller
{
    private int? StudentId => current.IsAuthenticated && User.IsInRole(Roles.Student) ? current.UserId : null;
    [AllowAnonymous, HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? track, CourseLevel? level, string? duration, string? tab, int page=1, CancellationToken ct=default)
    {
        if((tab is "mine" or "saved") && StudentId is null) return current.IsAuthenticated ? Forbid() : Challenge();
        return View(await paths.BrowseAsync(StudentId,q,track,level,duration,tab,page,ct));
    }
    [AllowAnonymous, HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var path = await paths.GetAsync(id,StudentId,ct);
        return path is null ? NotFound() : View(path);
    }
    [Authorize(Policy=Policies.StudentOnly),HttpPost("{id:int}/join"),ValidateAntiForgeryToken]
    public async Task<IActionResult> Join(int id,CancellationToken ct)
    {
        if(StudentId is not int student) return Forbid();
        if(!await paths.MembershipAsync(id,student,true,ct)) return NotFound();
        TempData["Success"] = "Path joined. Individual course access is unchanged.";
        return RedirectToAction(nameof(Details),new{id});
    }
    [Authorize(Policy=Policies.StudentOnly),HttpPost("{id:int}/save"),ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(int id,bool saved,CancellationToken ct)
    {
        if(StudentId is not int student) return Forbid();
        if(!await paths.SetSavedAsync(id,student,saved,ct)) return NotFound();
        return RedirectToAction(nameof(Details),new{id});
    }
}
