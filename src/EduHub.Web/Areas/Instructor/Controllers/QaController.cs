using System.ComponentModel.DataAnnotations;
using EduHub.Services.Abstractions;
using EduHub.Services.Common;
using EduHub.Services.Exceptions;
using EduHub.Services.Qa;
using EduHub.Web.ViewModels.Qa;
using EduHub.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Instructor.Controllers;

/// <summary>Instructor Q&amp;A for courses they own. Ownership is enforced by <see cref="IQaService"/>; foreign courses return 404.</summary>
public class QaController : InstructorAreaController
{
    private readonly IQaService _qa;
    private readonly ICurrentUser _me;

    public QaController(IQaService qa, ICurrentUser me)
    {
        _qa = qa;
        _me = me;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int courseId, int page = 1, int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
    {
        try
        {
            var result = await _qa.ListAsync(_me, courseId, page, pageSize, ct);
            return View(new QaIndexViewModel(courseId, result, PagerViewModel.From(result, nameof(Index), courseId)));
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
    public async Task<IActionResult> Answer(int courseId, int questionId, string? body, CancellationToken ct)
    {
        try
        {
            await _qa.PostAnswerAsync(_me, questionId, body ?? string.Empty, ct);
            TempData["Success"] = "Your answer was posted.";
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (ForbiddenException ex)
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
