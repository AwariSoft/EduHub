using System.ComponentModel.DataAnnotations;
using EduHub.Services.Abstractions;
using EduHub.Services.Announcements;
using EduHub.Services.Common;
using EduHub.Services.Exceptions;
using EduHub.Web.ViewModels.Announcements;
using EduHub.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Instructor.Controllers;

public class AnnouncementsController : InstructorAreaController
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
            var result = await _announcements.ListForInstructorAsync(_me.UserId!.Value, courseId, page, pageSize, ct);
            return View(new AnnouncementListViewModel(courseId, result, PagerViewModel.From(result, nameof(Index), courseId)));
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
    public async Task<IActionResult> Edit(int courseId, int announcementId, CancellationToken ct)
    {
        try
        {
            var dto = await _announcements.GetOwnedAsync(_me.UserId!.Value, announcementId, ct);
            return View(new AnnouncementEditViewModel(courseId, dto.AnnouncementId, dto.Title, dto.Body));
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Create(int courseId, string? title, string? body, CancellationToken ct) =>
        RunAsync(courseId, "Announcement published.",
            () => _announcements.CreateAsync(_me.UserId!.Value, courseId, title ?? string.Empty, body ?? string.Empty, ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Update(int courseId, int announcementId, string? title, string? body, CancellationToken ct) =>
        RunAsync(courseId, "Announcement saved.",
            () => _announcements.UpdateAsync(_me.UserId!.Value, announcementId, title ?? string.Empty, body ?? string.Empty, ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Delete(int courseId, int announcementId, CancellationToken ct) =>
        RunAsync(courseId, "Announcement deleted.",
            () => _announcements.DeleteAsync(_me.UserId!.Value, announcementId, ct));

    /// <summary>Expected failures become flash messages; unknown or foreign identifiers return 404.</summary>
    private async Task<IActionResult> RunAsync(int courseId, string successMessage, Func<Task> action)
    {
        try
        {
            await action();
            TempData["Success"] = successMessage;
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
