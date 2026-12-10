using EduHub.Services.Exceptions;
using EduHub.Services.InstructorVerification;
using EduHub.Services.Profiles;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Admin.Controllers;

public sealed class InstructorApplicationsController : AdminAreaController
{
    private readonly IProfileService _profiles;
    private readonly InstructorApplicationService _applications;
    public InstructorApplicationsController(IProfileService profiles, InstructorApplicationService applications)
    { _profiles = profiles; _applications = applications; }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        _applications.Enabled ? Conflict("Instructor verification review is not enabled until Phase 04E.") :
        View(await _profiles.ListPendingApplicationsAsync(ct));

    [HttpGet]
    public async Task<IActionResult> Review(int id, CancellationToken ct)
    {
        if (_applications.Enabled) return Conflict("Legacy review is disabled.");
        var application = (await _profiles.ListPendingApplicationsAsync(ct)).FirstOrDefault(x => x.UserId == id);
        return application is null ? NotFound() : View(application);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        try { await _profiles.ApproveInstructorAsync(id, ct); }
        catch (NotFoundException) { return NotFound(); }
        catch (ConflictException ex) { return Conflict(ex.Message); }
        TempData["Success"] = "Instructor application approved. The applicant must sign in again.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, CancellationToken ct)
    {
        try { await _profiles.RejectInstructorAsync(id, ct); }
        catch (NotFoundException) { return NotFound(); }
        catch (ConflictException ex) { return Conflict(ex.Message); }
        TempData["Success"] = "Instructor application rejected. The applicant remains a student.";
        return RedirectToAction(nameof(Index));
    }
}
