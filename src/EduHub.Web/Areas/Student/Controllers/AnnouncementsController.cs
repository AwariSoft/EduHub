using EduHub.Services.Abstractions;
using EduHub.Services.Announcements;
using EduHub.Services.Common;
using EduHub.Services.Exceptions;
using EduHub.Web.ViewModels.Announcements;
using EduHub.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Student.Controllers;

public class AnnouncementsController : StudentAreaController
{
    private readonly IAnnouncementService _announcements;
    private readonly ICurrentUser _me;

    public AnnouncementsController(IAnnouncementService announcements, ICurrentUser me)
    {
        _announcements = announcements;
        _me = me;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int courseId, int page = 1, int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
    {
        try
        {
            var result = await _announcements.ListForStudentAsync(_me.UserId!.Value, courseId, page, pageSize, ct);
            return View(new AnnouncementListViewModel(courseId, result, PagerViewModel.From(result, nameof(Index), courseId)));
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (ForbiddenException)
        {
            return View("~/Areas/Student/Views/Qa/NotEnrolled.cshtml", courseId);
        }
    }
}
