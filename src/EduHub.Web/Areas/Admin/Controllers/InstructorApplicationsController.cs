using EduHub.Services.Exceptions;
using EduHub.Services.Profiles;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Admin.Controllers;

public sealed class InstructorApplicationsController : AdminAreaController
{
    private readonly IProfileService _profiles;
    public InstructorApplicationsController(IProfileService profiles) => _profiles = profiles;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await _profiles.ListPendingApplicationsAsync(ct));

    [HttpGet]
    public async Task<IActionResult> Review(int id, CancellationToken ct)
    {
        var application = (await _profiles.ListPendingApplicationsAsync(ct)).FirstOrDefault(x => x.UserId == id);
        return application is null ? NotFound() : View(application);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        try { await _profiles.ApproveInstructorAsync(id, ct); }
        catch (NotFoundException) { return NotFound(); }
        TempData["Success"] = "Instructor application approved. The applicant must sign in again.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, CancellationToken ct)
    {
        try { await _profiles.RejectInstructorAsync(id, ct); }
        catch (NotFoundException) { return NotFound(); }
        TempData["Success"] = "Instructor application rejected. The applicant remains a student.";
        return RedirectToAction(nameof(Index));
    }
}
