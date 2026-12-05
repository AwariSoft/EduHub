using EduHub.Services.Exceptions;
using EduHub.Services.Accounts;
using Microsoft.AspNetCore.RateLimiting;
using EduHub.Services.Profiles;
using EduHub.Web.ViewModels.Instructor;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Web.Areas.Instructor.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SettingsController(InstructorPersonalProfileService profiles) : InstructorAreaController
{
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting(EduHub.Services.DependencyInjection.AuthRateLimitPolicy)]
    public async Task<IActionResult> CloseAccount([FromServices] IAccountService accounts, string? currentPassword, bool confirmClosure, CancellationToken ct)
    {
        if (!confirmClosure || string.IsNullOrWhiteSpace(currentPassword) || currentPassword.Length > 1024)
        { TempData["Error"] = "Enter your current password and confirm account closure."; return RedirectToAction(nameof(Index)); }
        try
        {
            var result = await accounts.CloseOwnInstructorAccountAsync(currentPassword, ct);
            if (!result.Succeeded) { TempData["Error"] = string.Join(" ", result.Errors); return RedirectToAction(nameof(Index)); }
            TempData["Success"] = "Your account has been closed. Your records have been retained.";
            return RedirectToAction("Index", "Home", new { area = "" });
        }
        catch (ForbiddenException) { return Forbid(); }
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try
        {
            var p = await profiles.GetSettingsAsync(ct);
            return View(new InstructorSettingsViewModel { DisplayName = p.DisplayName, Email = p.Email,
                EnrollmentEmails = p.EnrollmentEmails, ApprovalEmails = p.ApprovalEmails, PlatformEmails = p.PlatformEmails });
        }
        catch (ForbiddenException) { return Forbid(); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(InstructorSettingsViewModel vm, CancellationToken ct)
    {
        try
        {
            vm.Email = (await profiles.GetSettingsAsync(ct)).Email;
            if (!ModelState.IsValid) return View(vm);
            await profiles.SaveSettingsAsync(vm.DisplayName, vm.EnrollmentEmails, vm.ApprovalEmails, vm.PlatformEmails, ct);
        }
        catch (ForbiddenException) { return Forbid(); }
        catch (ArgumentException) { ModelState.AddModelError(nameof(vm.DisplayName), "Enter a valid full name."); return View(vm); }
        catch (DbUpdateException) { ModelState.AddModelError(string.Empty, "Settings could not be saved. Reload and try again."); return View(vm); }
        TempData["Success"] = "Settings updated.";
        return RedirectToAction(nameof(Index));
    }
}
