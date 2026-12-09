using EduHub.Services.Abstractions;
using EduHub.Services.Courses;
using EduHub.Services.Exceptions;
using EduHub.Web.ViewModels.Instructor;
using EduHub.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace EduHub.Web.Areas.Instructor.Controllers;

/// <summary>Instructor's own courses. The instructor id always comes from the signed-in user, never from the request.</summary>
public class CoursesController : InstructorAreaController
{
    private readonly ICourseService _courses;
    private readonly ICurrentUser _me;

    private readonly CourseThumbnailStore _thumbnails;

    public CoursesController(ICourseService courses, ICurrentUser me, CourseThumbnailStore thumbnails)
    {
        _courses = courses;
        _me = me;
        _thumbnails = thumbnails;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, string? q = null, string? status = null, string? task = null, string? category = null, int page = 1)
    {
        try
        {
            var all = await _courses.ListOwnedAsync(_me.UserId!.Value, ct);
            q = (q ?? string.Empty).Trim();
            if (q.Length > 120) q = q[..120];
            var validStatus = Enum.TryParse<EduHub.Data.Entities.CourseStatus>(status, true, out var parsed) && Enum.IsDefined(parsed);
            ViewData["Search"] = q;
            ViewData["StatusFilter"] = validStatus ? parsed.ToString() : string.Empty;
            ViewData["CourseTask"] = task is "students" or "questions" or "announcements" ? task : null;
            ViewData["TotalCourses"] = all.Count;
            category = (category ?? string.Empty).Trim();
            ViewData["Categories"] = all.Select(c => c.CategoryName).Distinct().OrderBy(x => x).ToList();
            ViewData["CategoryFilter"] = category;
            ViewData["StatusCounts"] = all.GroupBy(c => c.Status).ToDictionary(g => g.Key, g => g.Count());
            var filtered = all.Where(c => (!validStatus || c.Status == parsed) &&
                (category.Length == 0 || c.CategoryName == category) &&
                (q.Length == 0 || c.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || c.CategoryName.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
            const int pageSize = 8;
            var pages = Math.Max(1, (filtered.Count + pageSize - 1) / pageSize);
            page = Math.Clamp(page, 1, pages);
            ViewData["Page"] = page;
            ViewData["Pages"] = pages;
            ViewData["FilteredCount"] = filtered.Count;
            return View(filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList());
        }
        catch (ForbiddenException)
        {
            return Forbid();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, [FromServices] CourseOverviewService overview, CancellationToken ct)
    {
        try { return View(await overview.GetAsync(_me.UserId!.Value, id, ct)); }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> DetailsTab(int id, string tab, [FromServices] CourseOverviewService overview, CancellationToken ct, string? q = null, string? status = null, int page = 1, string? period = null, [FromServices] InstructorAnalyticsService? analytics = null)
    {
        Response.Headers["Cache-Control"] = "no-store";
        try
        {
            var owner = _me.UserId!.Value;
            switch (tab)
            {
                case "curriculum": return PartialView("_CourseDetailsCurriculum", await overview.CurriculumAsync(owner,id,ct));
                case "students": return PartialView("_CourseDetailsStudents", await overview.StudentsAsync(owner,id,q,status,page,ct));
                case "analytics": return PartialView("_CourseDetailsAnalytics", await analytics!.GetAsync(owner,id,period,ct));
                default: return BadRequest();
            }
        }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var vm = new CourseEditViewModel { CategoryOptions = await CategoryOptionsAsync(ct) };
        return View("Edit", vm);
    }

    [HttpPost]
    public async Task<IActionResult> ReviewAction(int id, string transition,
        [FromServices] CourseApprovalService approvals, CancellationToken ct, string? returnTo = null)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            await approvals.SubmitAsync(_me.UserId!.Value,id,transition,ct);
            if (transition == "delete")
            {
                TempData["Success"] = "Draft deleted.";
                return RedirectToAction(nameof(Index));
            }
            TempData["Success"] = transition switch
            {
                "submit" => "Course submitted for review.",
                "withdraw" => "Submission withdrawn. You can now edit the course.",
                "unpublish" => "Course removed from the public catalog. Existing learners retain access.",
                _ => "Course status updated."
            };
            if (transition is "withdraw" or "unpublish" or "revise") return RedirectToAction(nameof(Edit), new { id });
        }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
        catch (ValidationException ex) { TempData["Error"] = ex.Message; }
        return returnTo switch
        {
            "list" => RedirectToAction(nameof(Index)),
            "curriculum" => RedirectToAction("Index", "Curriculum", new { courseId = id }),
            "preview" => RedirectToAction("Preview", "Curriculum", new { courseId = id }),
            "details" => RedirectToAction(nameof(Details), new { id }),
            _ => RedirectToAction(nameof(Edit), new { id })
        };
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(CourseThumbnailStore.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = CourseThumbnailStore.MaxRequestBytes)]
    public async Task<IActionResult> Create(CourseEditViewModel vm, CancellationToken ct, string? intent = null)
    {
        vm.CourseId = null;
        vm.Status = null;
        vm.HasThumbnail = false;
        vm.HasLearnerHistory = false;
        vm.RemoveThumbnail = false;
        vm.CategoryOptions = await CategoryOptionsAsync(ct);
        if (!ModelState.IsValid) return View("Edit", vm);

        string? key = null;
        try
        {
            key = await SaveThumbnailAsync(vm, ct);
            var id = await _courses.CreateAsync(_me.UserId!.Value, vm.ToRequest(key), ct);
            TempData["Success"] = "Draft course created.";
            if (intent == "curriculum")
                return RedirectToAction("Index", "Curriculum", new { courseId = id });
            return RedirectToAction(nameof(Edit), new { id });
        }
        catch (ValidationException ex)
        {
            await _thumbnails.DiscardUncommittedAsync(key);
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Edit", vm);
        }
        catch (ForbiddenException)
        {
            await _thumbnails.DiscardUncommittedAsync(key);
            return Forbid();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, [FromServices] CourseApprovalService approvals, CancellationToken ct)
    {
        try
        {
            var detail = await _courses.GetOwnedAsync(_me.UserId!.Value, id, ct);
            var vm = CourseEditViewModel.FromDetail(detail);
            ViewData["ReviewHistory"] = await approvals.HistoryAsync(id,ct);
            if (vm.IsEditable) ViewData["ReviewReadiness"] = await approvals.ReadinessAsync(_me.UserId!.Value, id, ct);
            vm.CategoryOptions = await CategoryOptionsAsync(ct);
            return View(vm);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (ForbiddenException)
        {
            return Forbid();
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(CourseThumbnailStore.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = CourseThumbnailStore.MaxRequestBytes)]
    public async Task<IActionResult> Edit(int id, CourseEditViewModel vm, [FromServices] CourseApprovalService approvals, CancellationToken ct, string? intent = null)
    {
        // Restore server-owned display state before redisplaying an invalid POST.
        // Do not replace the submitted RowVersion: the service must detect stale edits.
        try
        {
            var existing = await _courses.GetOwnedAsync(_me.UserId!.Value, id, ct);
            vm.CourseId = id;
            vm.Status = existing.Status;
            vm.HasThumbnail = existing.HasThumbnail;
            vm.HasLearnerHistory = existing.HasLearnerHistory;
            if (!vm.IsEditable) return Forbid();
            ViewData["ReviewHistory"] = await approvals.HistoryAsync(id, ct);
            ViewData["ReviewReadiness"] = await approvals.ReadinessAsync(_me.UserId!.Value, id, ct);
        }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
        vm.CategoryOptions = await CategoryOptionsAsync(ct);
        if (vm.RowVersion is null)
        {
            // Form tampering or a stale page; the version is required for the concurrency check.
            ModelState.AddModelError(string.Empty, "The course version is missing. Reload the page and try again.");
        }
        if (!ModelState.IsValid || vm.RowVersion is null) return View(vm);

        string? key = null;
        try
        {
            key = await SaveThumbnailAsync(vm, ct);
            await _courses.UpdateDraftAsync(_me.UserId!.Value, id, vm.ToRequest(key), vm.RowVersion, ct);
            TempData["Success"] = "Course information saved.";
        }
        catch (NotFoundException)
        {
            await _thumbnails.DiscardUncommittedAsync(key);
            return NotFound();
        }
        catch (ForbiddenException ex)
        {
            await _thumbnails.DiscardUncommittedAsync(key);
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(vm);
        }
        catch (ConflictException ex)
        {
            await _thumbnails.DiscardUncommittedAsync(key);
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(vm);
        }
        catch (ValidationException ex)
        {
            await _thumbnails.DiscardUncommittedAsync(key);
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(vm);
        }
        if (intent == "submit")
        {
            try
            {
                await approvals.SubmitAsync(_me.UserId!.Value, id, "submit", ct);
                TempData["Success"] = "Changes saved and course submitted for review.";
            }
            catch (NotFoundException) { return NotFound(); }
            catch (ForbiddenException) { return Forbid(); }
            catch (ValidationException ex) { TempData["Error"] = "Changes were saved, but the course was not submitted. " + ex.Message; }
        }
        if (intent == "curriculum") return RedirectToAction("Index", "Curriculum", new { courseId = id });
        return RedirectToAction(nameof(Edit), new { id });
    }

    private async Task<string?> SaveThumbnailAsync(CourseEditViewModel vm, CancellationToken ct)
    {
        if (vm.Thumbnail is null) return null;
        if (vm.RemoveThumbnail) throw new ValidationException("Select either replacement or removal, not both.");
        try { return await _thumbnails.SaveAsync(vm.Thumbnail, ct); }
        catch (IOException) { throw new ValidationException("Image storage is unavailable. Please try again."); }
        catch (UnauthorizedAccessException) { throw new ValidationException("Image storage is unavailable. Please contact the administrator."); }
    }

    private async Task<IEnumerable<SelectListItem>> CategoryOptionsAsync(CancellationToken ct) =>
        (await _courses.GetCategoriesAsync(ct))
            .Select(c => new SelectListItem(c.Name, c.CategoryId.ToString()));
}
