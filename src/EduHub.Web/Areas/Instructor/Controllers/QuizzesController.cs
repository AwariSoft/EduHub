using System.ComponentModel.DataAnnotations;
using EduHub.Services.Abstractions;
using EduHub.Services.Exceptions;
using EduHub.Services.Quizzes;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Instructor.Controllers;

public sealed class QuizzesController(QuizAuthoringService quizzes, ICurrentUser user) : InstructorAreaController
{
    [HttpGet]
    public async Task<IActionResult> Edit(int courseId, int? sectionId, CancellationToken ct)
    {
        try { return View(await quizzes.ReadAsync(user.UserId!.Value, courseId, sectionId, ct)); }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
    }

    [HttpPost]
    public Task<IActionResult> Save(int courseId, int? sectionId, string? title, int threshold, bool required, CancellationToken ct) =>
        Change(courseId, sectionId, () => quizzes.SaveAsync(user.UserId!.Value, courseId, sectionId, title ?? "", threshold, required, ct));

    [HttpPost]
    public Task<IActionResult> Question(int courseId, int? sectionId, string? kind, string? prompt, string? explanation,
        int points, string? choices, int correctChoice, int? removeId, CancellationToken ct) =>
        Change(courseId, sectionId, () => quizzes.QuestionAsync(user.UserId!.Value, courseId, sectionId, kind ?? "", prompt ?? "",
            explanation ?? "", points, choices, correctChoice, removeId, ct));

    private async Task<IActionResult> Change(int courseId, int? sectionId, Func<Task> action)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await action(); }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
        catch (ValidationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Edit), new { courseId, sectionId });
    }
}
