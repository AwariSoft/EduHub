using System.ComponentModel.DataAnnotations;
using EduHub.Services.Abstractions;
using EduHub.Services.Curriculum;
using EduHub.Services.Courses;
using EduHub.Services.Exceptions;
using EduHub.Web.ViewModels.Instructor;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Instructor.Controllers;

/// <summary>
/// Course curriculum builder. Every action resolves the owner from the signed-in user and delegates
/// ownership, draft-state and identifier checks to <see cref="ICurriculumService"/>.
/// </summary>
public class CurriculumController : InstructorAreaController
{
    private readonly ICurriculumService _curriculum;
    private readonly ICurrentUser _me;

    public CurriculumController(ICurriculumService curriculum, ICurrentUser me)
    {
        _curriculum = curriculum;
        _me = me;
    }

    public sealed record LayoutRequest(List<SectionLayoutRequest>? Sections);

    public sealed record SectionLayoutRequest(int SectionId, List<int>? LessonIds);

    [HttpGet]
    public async Task<IActionResult> Index(int courseId, [FromServices] CourseApprovalService approvals, CancellationToken ct)
    {
        try
        {
            var model = CurriculumBuilderViewModel.From(await _curriculum.GetAsync(_me.UserId!.Value, courseId, ct));
            if (CourseEditingPolicy.CanEditInformation(model.Status))
                ViewData["ReviewReadiness"] = await approvals.ReadinessAsync(_me.UserId!.Value, courseId, ct);
            return View(model);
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

    [HttpGet]
    public async Task<IActionResult> Preview(int courseId, [FromServices] CourseApprovalService approvals, CancellationToken ct)
    {
        try
        {
            var model = CurriculumBuilderViewModel.From(await _curriculum.GetAsync(_me.UserId!.Value, courseId, ct));
            if (CourseEditingPolicy.CanEditInformation(model.Status))
                ViewData["ReviewReadiness"] = await approvals.ReadinessAsync(_me.UserId!.Value, courseId, ct);
            return View(model);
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
    public Task<IActionResult> AddSection(int courseId, string? title, CancellationToken ct) =>
        RunFormAsync(courseId, "Section added.", () => _curriculum.AddSectionAsync(_me.UserId!.Value, courseId, title ?? string.Empty, ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> RenameSection(int courseId, int sectionId, string? title, CancellationToken ct) =>
        RunFormAsync(courseId, "Section renamed.", () => _curriculum.RenameSectionAsync(_me.UserId!.Value, courseId, sectionId, title ?? string.Empty, ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteSection(int courseId, int sectionId, CancellationToken ct) =>
        RunFormAsync(courseId, "Section and its lessons removed.", () => _curriculum.DeleteSectionAsync(_me.UserId!.Value, courseId, sectionId, ct));

    [HttpGet]
    public Task<IActionResult> NewLesson(int courseId, int sectionId, CancellationToken ct) =>
        LessonEditorAsync(courseId, sectionId, null, null, false, ct);

    [HttpGet]
    public Task<IActionResult> EditLesson(int courseId, int lessonId, CancellationToken ct) =>
        LessonEditorAsync(courseId, null, lessonId, null, false, ct);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> SaveNewLesson(int courseId, int sectionId, LessonFormViewModel form, CancellationToken ct) =>
        LessonEditorAsync(courseId, sectionId, null, form, true, ct);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> SaveEditedLesson(int courseId, int lessonId, LessonFormViewModel form, CancellationToken ct) =>
        LessonEditorAsync(courseId, null, lessonId, form, true, ct);

    private async Task<IActionResult> LessonEditorAsync(int courseId, int? sectionId, int? lessonId,
        LessonFormViewModel? form, bool save, CancellationToken ct)
    {
        try
        {
            var course = CurriculumBuilderViewModel.From(await _curriculum.GetAsync(_me.UserId!.Value, courseId, ct));
            if (!course.IsEditable) return Forbid();
            var section = lessonId.HasValue
                ? course.Sections.FirstOrDefault(s => s.Lessons.Any(l => l.LessonId == lessonId.Value))
                : course.Sections.FirstOrDefault(s => s.SectionId == sectionId);
            if (section is null) return NotFound();
            var lesson = lessonId.HasValue ? section.Lessons.First(l => l.LessonId == lessonId.Value) : null;
            form ??= lesson is null ? new LessonFormViewModel { DurationMinutes = 5 } : LessonFormViewModel.FromLesson(lesson);
            form.SectionId = section.SectionId;
            if (save && ModelState.IsValid)
            {
                try
                {
                    if (lesson is null)
                        await _curriculum.AddLessonAsync(_me.UserId!.Value, courseId, section.SectionId, form.ToRequest(), ct);
                    else
                        await _curriculum.UpdateLessonAsync(_me.UserId!.Value, courseId, lesson.LessonId, form.ToRequest(), ct);
                    TempData["Success"] = lesson is null ? "Lesson added." : "Lesson saved.";
                    return RedirectToAction(nameof(Index), new { courseId });
                }
                catch (ValidationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
                catch (ConflictException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
            }
            ViewData["CourseId"] = courseId;
            ViewData["CourseTitle"] = course.CourseTitle;
            ViewData["SectionId"] = section.SectionId;
            ViewData["SectionTitle"] = section.Title;
            ViewData["LessonId"] = lessonId;
            ViewData["Order"] = lesson is null ? section.Lessons.Count + 1 : section.Lessons.ToList().FindIndex(l => l.LessonId == lesson.LessonId) + 1;
            return View("LessonEditor", form);
        }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> AddLesson(int courseId, LessonFormViewModel form, CancellationToken ct) =>
        RunLessonFormAsync(courseId, form, "Lesson added.",
            () => _curriculum.AddLessonAsync(_me.UserId!.Value, courseId, form.SectionId, form.ToRequest(), ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> UpdateLesson(int courseId, int lessonId, LessonFormViewModel form, CancellationToken ct) =>
        RunLessonFormAsync(courseId, form, "Lesson saved.",
            () => _curriculum.UpdateLessonAsync(_me.UserId!.Value, courseId, lessonId, form.ToRequest(), ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteLesson(int courseId, int lessonId, CancellationToken ct) =>
        RunFormAsync(courseId, "Lesson removed.", () => _curriculum.DeleteLessonAsync(_me.UserId!.Value, courseId, lessonId, ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> MoveSection(int courseId, int sectionId, int delta, CancellationToken ct)
    {
        if (delta is not (-1 or 1)) return Task.FromResult<IActionResult>(BadRequest());
        return RunFormAsync(courseId, null, () => _curriculum.MoveSectionAsync(_me.UserId!.Value, courseId, sectionId, delta, ct));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> MoveLesson(int courseId, int lessonId, int delta, CancellationToken ct)
    {
        if (delta is not (-1 or 1)) return Task.FromResult<IActionResult>(BadRequest());
        return RunFormAsync(courseId, null, () => _curriculum.MoveLessonAsync(_me.UserId!.Value, courseId, lessonId, delta, ct));
    }

    /// <summary>Drag-and-drop endpoint. Sends the complete order; the server validates it in one transaction.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLayout(int courseId, [FromBody] LayoutRequest? request, CancellationToken ct)
    {
        if (request?.Sections is null) return BadRequest(new { message = "The curriculum order is missing." });

        var layout = request.Sections
            .Select(s => new SectionLayout(s.SectionId, s.LessonIds ?? []))
            .ToList();
        try
        {
            await _curriculum.SaveLayoutAsync(_me.UserId!.Value, courseId, layout, ct);
            return NoContent();
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (ForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
        catch (ConflictException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    private async Task<IActionResult> RunLessonFormAsync(int courseId, LessonFormViewModel form, string successMessage, Func<Task> action)
    {
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage;
            TempData["Error"] = firstError ?? "Check the lesson fields and try again.";
            return RedirectToAction(nameof(Index), new { courseId });
        }
        return await RunFormAsync(courseId, successMessage, action);
    }

    /// <summary>
    /// Runs a form-post mutation and redirects back to the builder. Expected failures become flash messages;
    /// unknown or foreign identifiers return 404 without revealing whether the id exists.
    /// </summary>
    private async Task<IActionResult> RunFormAsync(int courseId, string? successMessage, Func<Task> action)
    {
        try
        {
            await action();
            if (successMessage is not null) TempData["Success"] = successMessage;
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
        catch (ValidationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index), new { courseId });
    }
}
