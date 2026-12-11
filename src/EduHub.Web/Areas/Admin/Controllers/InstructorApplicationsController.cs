using System.ComponentModel.DataAnnotations;
using EduHub.Data.Entities;
using EduHub.Services.Exceptions;
using EduHub.Services.InstructorVerification;
using EduHub.Services.Profiles;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Web.Areas.Admin.Controllers;

public sealed class InstructorDecisionInput
{
    [Required] public InstructorReviewDecision? Decision { get; set; }
    [Required, Range(0, 20)] public int? Experience { get; set; }
    [Required, Range(0, 15)] public int? Qualifications { get; set; }
    [Required, Range(0, 25)] public int? Portfolio { get; set; }
    [Required, Range(0, 30)] public int? Teaching { get; set; }
    [Required, Range(0, 10)] public int? Completeness { get; set; }
    public bool EvidenceVerified { get; set; }
    [Required, StringLength(1000)] public string? Reason { get; set; }
}

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InstructorApplicationsController(IProfileService profiles, InstructorApplicationService applications,
    InstructorReviewService reviews, InstructorDocumentService documents, ILogger<InstructorApplicationsController> log) : AdminAreaController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, InstructorApplicationStatus? status = null, int page = 1)
    {
        if (!applications.Enabled) return View(await profiles.ListPendingApplicationsAsync(ct));
        if (!ModelState.IsValid) return BadRequest();
        try { return View("VerificationIndex", await reviews.ListAsync(status, page, ct)); }
        catch (ForbiddenException) { return Forbid(); }
        catch (ArgumentException) { return BadRequest(); }
    }

    [HttpGet]
    public async Task<IActionResult> Review(int id, CancellationToken ct)
    {
        if (!applications.Enabled)
        {
            var application = (await profiles.ListPendingApplicationsAsync(ct)).FirstOrDefault(x => x.UserId == id);
            return application is null ? NotFound() : View(application);
        }
        try { return View("VerificationReview", await reviews.GetAsync(id, ct)); }
        catch (ForbiddenException) { return Forbid(); }
        catch (NotFoundException) { return NotFound(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Begin(int id, string? version, CancellationToken ct) =>
        ChangeAsync(id, () => reviews.BeginAsync(id, version, ct), "Review started.");

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Decide(int id, string? version, InstructorDecisionInput input, CancellationToken ct)
    {
        if (!applications.Enabled) return Task.FromResult<IActionResult>(Forbid());
        if (!ModelState.IsValid || input.Decision is not InstructorReviewDecision decision ||
            input.Experience is not int experience || input.Qualifications is not int qualifications ||
            input.Portfolio is not int portfolio || input.Teaching is not int teaching || input.Completeness is not int completeness)
            return Task.FromResult<IActionResult>(BadRequest("A decision, all five scores, and a reason are required."));
        return ChangeAsync(id, () => reviews.DecideAsync(id, version, decision,
            new InstructorEvaluation(experience, qualifications, portfolio, teaching, completeness),
            input.EvidenceVerified, input.Reason, ct), "Decision recorded. Approved applicants must sign in again.");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadEvidence(int id, int documentId, CancellationToken ct)
    {
        try
        {
            await reviews.EnsureDownloadAsync(id, documentId, ct);
            var file = await documents.DownloadAsync(documentId, ct);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (ForbiddenException) { return Forbid(); }
        catch (NotFoundException) { return NotFound(); }
        catch (Exception ex) when (ex is Azure.RequestFailedException or IOException or InvalidOperationException or ArgumentException)
        {
            log.LogWarning("Evidence download blocked for application {ApplicationId}: {ErrorType}", id, ex.GetType().Name);
            return Conflict("Evidence is unavailable or its security verification failed.");
        }
    }

    private async Task<IActionResult> ChangeAsync(int id, Func<Task> action, string success)
    {
        try { await action(); TempData["Success"] = success; return RedirectToAction(nameof(Review), new { id }); }
        catch (ForbiddenException) { return Forbid(); }
        catch (NotFoundException) { return NotFound(); }
        catch (Exception ex) when (ex is ConflictException or ArgumentException)
        { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Review), new { id }); }
        catch (Exception ex) when (ex is DbUpdateException or System.Data.Common.DbException or Azure.RequestFailedException or IOException or InvalidOperationException)
        {
            log.LogWarning("Instructor review operation failed for application {ApplicationId}: {ErrorType}", id, ex.GetType().Name);
            TempData["Error"] = "The review could not be completed. Reload and verify the current decision before retrying.";
            return RedirectToAction(nameof(Review), new { id });
        }
    }

    // Retain legacy routes only when the feature switch is off. ProfileService also blocks them when enabled.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        if (applications.Enabled) return Conflict("Legacy review is disabled.");
        try { await profiles.ApproveInstructorAsync(id, ct); }
        catch (NotFoundException) { return NotFound(); }
        catch (ConflictException ex) { return Conflict(ex.Message); }
        TempData["Success"] = "Instructor application approved. The applicant must sign in again.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, CancellationToken ct)
    {
        if (applications.Enabled) return Conflict("Legacy review is disabled.");
        try { await profiles.RejectInstructorAsync(id, ct); }
        catch (NotFoundException) { return NotFound(); }
        catch (ConflictException ex) { return Conflict(ex.Message); }
        TempData["Success"] = "Instructor application rejected. The applicant remains a student.";
        return RedirectToAction(nameof(Index));
    }
}
