using EduHub.Data.Entities;
using EduHub.Services.Exceptions;
using EduHub.Services.InstructorVerification;
using EduHub.Web.ViewModels.Instructor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InstructorApplicationController(InstructorApplicationService applications,
    InstructorDocumentService documents, ILogger<InstructorApplicationController> log) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int step = 1, CancellationToken ct = default)
    {
        try { return await PageAsync(Math.Clamp(step, 1, 4), ct); }
        catch (ForbiddenException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Start(int applicationId, string? version, CancellationToken ct) =>
        ExecuteAsync(() => applications.StartAsync(applicationId, version, ct), 1, "Draft is ready.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(int applicationId, string? version, int step, [Bind(Prefix = "Input")] InstructorApplicationInput input, CancellationToken ct)
    {
        if (step is < 1 or > 3) return BadRequest();
        if (!ModelState.IsValid)
        {
            TempData["ApplicationError"] = "Check the field lengths and experience range, then try again.";
            return RedirectToAction(nameof(Index), new { step });
        }
        try
        {
            await applications.SaveStepAsync(applicationId, version, step, input.ToQualifications(), ct);
            TempData["Success"] = "Draft saved.";
            return RedirectToAction(nameof(Index), new { step = step + 1 });
        }
        catch (Exception ex) when (IsExpected(ex)) { return Failure(ex, step); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public Task<IActionResult> Upload(int applicationId, InstructorDocumentType type, IFormFile? file, CancellationToken ct) =>
        ExecuteAsync(async () =>
        {
            await applications.EnsureDocumentActorAsync(ct);
            if (!ModelState.IsValid || file is null || file.Length <= 0 || file.Length > 5 * 1024 * 1024)
                throw new ArgumentException("Choose a supported document up to 5 MiB.");
            await using var stream = file.OpenReadStream();
            await documents.UploadAsync(applicationId, type, file.FileName, stream, ct);
        }, 3, "Document uploaded. Wait for the security scan, then refresh its status.");

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Refresh(int documentId, CancellationToken ct) => ExecuteAsync(async () =>
    {
        await applications.EnsureDocumentActorAsync(ct);
        await documents.RefreshScanAsync(documentId, ct);
    }, 3, "Scan status refreshed.");

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Remove(int documentId, CancellationToken ct) => ExecuteAsync(async () =>
    {
        await applications.EnsureDocumentActorAsync(ct);
        await documents.RemoveAsync(documentId, ct);
    }, 3, "Document removed.");

    [HttpGet]
    public async Task<IActionResult> Download(int documentId, CancellationToken ct)
    {
        try
        {
            // Applicant route only; admin downloads will have a separate route in 04E.
            var workspace = await applications.GetAsync(ct);
            if (!workspace.Documents.Any(d => d.Id == documentId)) return NotFound();
            var file = await documents.DownloadAsync(documentId, ct);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (Exception ex) when (IsExpected(ex)) { return Failure(ex, 3); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Submit(int applicationId, string? version, bool acceptTerms, CancellationToken ct) =>
        ExecuteAsync(() => applications.SubmitAsync(applicationId, version, acceptTerms, ct), 4,
            "Application submitted. Your student access remains unchanged while it is reviewed.");

    private async Task<IActionResult> PageAsync(int step, CancellationToken ct)
    {
        var workspace = await applications.GetAsync(ct);
        return View("Index", new InstructorApplicationPage(workspace, step, InstructorApplicationInput.From(workspace.Application)));
    }

    private async Task<IActionResult> ExecuteAsync(Func<Task> action, int step, string message)
    {
        try
        {
            await action();
            TempData["Success"] = message;
            return RedirectToAction(nameof(Index), new { step });
        }
        catch (Exception ex) when (IsExpected(ex)) { return Failure(ex, step); }
    }

    private static bool IsExpected(Exception ex) => ex is ForbiddenException or NotFoundException or ConflictException
        or ArgumentException or InvalidOperationException or DbUpdateException or IOException or Azure.RequestFailedException;

    private IActionResult Failure(Exception ex, int step)
    {
        if (ex is ForbiddenException) return Forbid();
        if (ex is NotFoundException) return NotFound();
        if (ex is ConflictException or ArgumentException)
            TempData["ApplicationError"] = ex.Message;
        else if (ex is InvalidOperationException && (ex.Message is "Application qualifications or terms are incomplete." or
            "Exactly one clean CV and up to five clean certificates are required."))
            TempData["ApplicationError"] = ex.Message;
        else
        {
            log.LogWarning("Instructor application operation failed: {ExceptionType}.", ex.GetType().Name);
            TempData["ApplicationError"] = "The application could not be updated. Reload and try again.";
        }
        return RedirectToAction(nameof(Index), new { step });
    }
}
