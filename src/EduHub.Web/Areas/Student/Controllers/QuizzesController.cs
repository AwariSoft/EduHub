using System.ComponentModel.DataAnnotations;
using EduHub.Services.Abstractions;
using EduHub.Services.Exceptions;
using EduHub.Services.Quizzes;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Student.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class QuizzesController(StudentQuizService quizzes, ICurrentUser user) : StudentAreaController
{
    [HttpGet]
    public async Task<IActionResult> Availability(int courseId, CancellationToken ct)
    {
        try { return Json(await quizzes.LinksAsync(user.UserId!.Value, courseId, ct)); }
        catch (NotFoundException) { return NotFound(); }
    }

    [HttpPost]
    public async Task<IActionResult> Start(int courseId, int quizId, CancellationToken ct)
    {
        try
        {
            var id = await quizzes.StartAsync(user.UserId!.Value, courseId, quizId, ct);
            return RedirectToAction(nameof(Attempt), new { courseId, id });
        }
        catch (NotFoundException) { return NotFound(); }
        catch (ValidationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction("Course","Learning",new { courseId });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Attempt(int courseId, int id, CancellationToken ct)
    {
        try { return View(await quizzes.ReadAsync(user.UserId!.Value, courseId, id, ct)); }
        catch (NotFoundException) { return NotFound(); }
    }

    [HttpPost]
    public async Task<IActionResult> Submit(int courseId, int id, Dictionary<int,string> responses, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await quizzes.SubmitAsync(user.UserId!.Value, courseId, id, responses, ct); }
        catch (NotFoundException) { return NotFound(); }
        catch (ValidationException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Attempt), new { courseId, id });
    }
}
