using System.ComponentModel.DataAnnotations;
using EduHub.Services.Abstractions;
using EduHub.Services.Common;
using EduHub.Services.Exceptions;
using EduHub.Services.Qa;
using EduHub.Web.ViewModels.Qa;
using EduHub.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Student.Controllers;

/// <summary>Student course Q&amp;A. Reading and asking require an active enrolment; the service enforces it.</summary>
public class QaController : StudentAreaController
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
            return View("NotEnrolled", courseId);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ask(int courseId, string? title, string? body, CancellationToken ct)
    {
        try
        {
            await _qa.PostQuestionAsync(_me, courseId, title ?? string.Empty, body ?? string.Empty, ct);
            TempData["Success"] = "Your question was posted.";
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
