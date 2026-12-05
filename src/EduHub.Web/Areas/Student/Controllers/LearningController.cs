using EduHub.Services.Abstractions;
using EduHub.Services.Media;
using EduHub.Services.Learning;
using EduHub.Services.Exceptions;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Student.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LearningController(StudentPlaybackService playback, StudentLearningService learning, EduHub.Services.Quizzes.StudentQuizService quizzes, ICurrentUser user) : StudentAreaController
{
    private int StudentId => user.UserId!.Value;

    [HttpGet]
    public async Task<IActionResult> Resource(int courseId, int lessonId, int id, CancellationToken ct)
    {
        var uri = await playback.GetResourceAsync(StudentId, courseId, lessonId, id, ct);
        return uri == null ? NotFound() : Redirect(uri.AbsoluteUri);
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await learning.LibraryAsync(StudentId, ct));

    [HttpGet]
    public async Task<IActionResult> Course(int courseId, int? lessonId, CancellationToken ct)
    {
        var page = await learning.ReadAsync(StudentId, courseId, lessonId, ct);
        if (page == null) return NotFound();
        try { ViewData["Quizzes"] = await quizzes.LinksAsync(StudentId, courseId, ct); }
        catch (NotFoundException) { return NotFound(); }
        return View(page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Progress(int courseId, int lessonId, int position, bool start, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { return Json(await learning.RecordAsync(StudentId, courseId, lessonId, position, start, ct)); }
        catch (NotFoundException) { return NotFound(); }
        catch (ValidationException ex) { return BadRequest(ex.Message); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Bookmark(int courseId, int lessonId, bool bookmarked, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await learning.BookmarkAsync(StudentId, courseId, lessonId, bookmarked, ct); }
        catch (NotFoundException) { return NotFound(); }
        return RedirectToAction(nameof(Course), new { courseId, lessonId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Note(int courseId, int lessonId, int? noteId, string? body, int position, bool delete, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await learning.SaveNoteAsync(StudentId, courseId, lessonId, noteId, body, position, delete, ct); }
        catch (NotFoundException) { return NotFound(); }
        catch (ValidationException ex) { TempData["Error"] = ex.Message; }
        return Redirect(Url.Action(nameof(Course), new { courseId, lessonId }) + "#notes");
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Video(int courseId, int lessonId, CancellationToken ct)
    {
        var uri = await playback.GetVideoAsync(user.UserId!.Value, courseId, lessonId, ct);
        return uri is null ? NotFound() : Redirect(uri.AbsoluteUri);
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Poster(int courseId, int lessonId, CancellationToken ct)
    {
        var uri = await playback.GetVideoAsync(StudentId, courseId, lessonId, ct, poster: true);
        return uri is null ? NotFound() : Redirect(uri.AbsoluteUri);
    }
}
