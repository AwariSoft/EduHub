using System.ComponentModel.DataAnnotations;
using EduHub.Data.Entities;
using EduHub.Data;
using Microsoft.EntityFrameworkCore;
using EduHub.Services.Abstractions;
using EduHub.Services.Courses;
using EduHub.Services.Exceptions;
using EduHub.Services.Media;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Admin.Controllers;

public sealed class CourseApprovalsController(CourseApprovalService approvals, ICurrentUser user) : AdminAreaController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q, CourseStatus? status, int page=1,CancellationToken ct=default, DateTime? since=null)
    {
        if (!ModelState.IsValid) return BadRequest();
        var db = HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
        ViewData["Counts"] = await db.Courses.AsNoTracking().GroupBy(x=>x.Status).Select(g=>new { Status=g.Key, Count=g.Count() }).ToDictionaryAsync(x=>x.Status,x=>x.Count,ct);
        ViewData["Search"] = q;
        ViewData["Since"] = since?.ToString("yyyy-MM-dd");
        ViewData["Status"] = status;
        ViewData["Page"] = Math.Clamp(page,1,10000);
        return View(await approvals.ListAsync(q,status,page,ct,since));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var view = await approvals.DetailAsync(id,ct);
        return view == null ? NotFound() : View(view);
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Preview(int id, int lessonId, [FromServices] LocalLessonMedia media, CancellationToken ct)
    {
        try { return File(await media.OpenForReviewAsync(id, lessonId, ct), "video/mp4", enableRangeProcessing: true); }
        catch (NotFoundException) { return NotFound(); }
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int id,string decision,string? reason,string? version,CancellationToken ct)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(version)) return BadRequest();
        try { await approvals.DecideAsync(user.UserId!.Value,id,Convert.FromBase64String(version),decision,reason,ct); }
        catch (FormatException) { return BadRequest(); }
        catch (NotFoundException) { return NotFound(); }
        catch (ValidationException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Details),new { id }); }
        TempData["Success"] = "Course review decision recorded.";
        return RedirectToAction(nameof(Details),new { id });
    }
}
