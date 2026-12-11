using EduHub.Services.Abstractions;
using EduHub.Services.InstructorVerification;
using EduHub.Services.Exceptions;
using EduHub.Services.Profiles;
using EduHub.Web.ViewModels.Account;
using EduHub.Services.Authorization;
using EduHub.Services.Learning;
using EduHub.Services.Certificates;
using EduHub.Web.Infrastructure;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Controllers;

/// <summary>Always acts on the signed-in user; no user id is accepted from the client.</summary>
[Authorize]
public class ProfileController : Controller
{
    private readonly IProfileService _profiles;
    private readonly ICurrentUser _me;

    public ProfileController(IProfileService profiles, ICurrentUser me)
    {
        _profiles = profiles;
        _me = me;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromServices] StudentLearningService learning, [FromServices] CertificateService certificates,
        [FromServices] InstructorPersonalProfileService avatars, [FromServices] IAuthorizationService authorization, CancellationToken ct)
    {
        if (User.IsInRole(Roles.Instructor))
        {
            if (!(await authorization.AuthorizeAsync(User, HttpContext, Policies.InstructorOnly)).Succeeded) return Forbid();
            return RedirectToAction("Index", "MyProfile", new { area = "Instructor" });
        }
        var p = await _profiles.GetAsync(_me.UserId!.Value, ct);
        if (User.IsInRole(Roles.Student) && !User.IsInRole(Roles.Admin))
        {
            ViewData["Learning"] = await learning.LibraryAsync(p.UserId, ct);
            ViewData["Certificates"] = await certificates.CoursesAsync(p.UserId, ct);
            ViewData["HasAvatar"] = await avatars.HasOwnAvatarAsync(ct);
            return View("Student", p);
        }
        return View(ToViewModel(p));
    }

    [HttpPost]
    public async Task<IActionResult> Index(ProfileViewModel vm, [FromServices] IAuthorizationService authorization, CancellationToken ct)
    {
        if (User.IsInRole(Roles.Instructor) && !(await authorization.AuthorizeAsync(User, HttpContext, Policies.InstructorOnly)).Succeeded) return Forbid();
        if (!ModelState.IsValid) return View(vm);
        try
        {
            await _profiles.UpdateAsync(_me.UserId!.Value,
                new UpdateProfileRequest(vm.DisplayName, vm.StudentPreferences, vm.InstructorBio), ct);
        }
        catch (NotFoundException)
        {
            return NotFound();
        }

        TempData["Success"] = "Profile updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet, Authorize(Policy = Policies.StudentOnly)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Edit([FromServices] InstructorPersonalProfileService avatars, CancellationToken ct)
    {
        var p = await _profiles.GetAsync(_me.UserId!.Value, ct);
        return View(new StudentProfileEditViewModel { DisplayName = p.DisplayName, StudentPreferences = p.StudentPreferences,
            Email = p.Email, SavedDisplayName = p.DisplayName, HasAvatar = await avatars.HasOwnAvatarAsync(ct) });
    }

    [HttpPost, Authorize(Policy = Policies.StudentOnly), ValidateAntiForgeryToken]
    [RequestSizeLimit(3 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 3 * 1024 * 1024)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Edit(StudentProfileEditViewModel vm, [FromServices] InstructorPersonalProfileService avatars, CancellationToken ct)
    {
        var p = await _profiles.GetAsync(_me.UserId!.Value, ct);
        vm.Email = p.Email;
        vm.SavedDisplayName = p.DisplayName;
        vm.HasAvatar = await avatars.HasOwnAvatarAsync(ct);
        if (vm.Picture is not null && vm.RemovePicture) ModelState.AddModelError(nameof(vm.Picture), "Choose replacement or removal, not both.");
        if (!ModelState.IsValid) return View(vm);
        try
        {
            var png = vm.Picture is null ? null : await ProfileAvatarEncoder.EncodeAsync(vm.Picture, ct);
            await _profiles.UpdateStudentAsync(p.UserId, vm.DisplayName, vm.StudentPreferences, png, vm.RemovePicture, ct);
        }
        catch (ValidationException ex) { ModelState.AddModelError(nameof(vm.Picture), ex.Message); return View(vm); }
        catch (ArgumentException ex) { ModelState.AddModelError(string.Empty, ex.Message); return View(vm); }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
        catch (DbUpdateException) { ModelState.AddModelError(string.Empty, "Profile could not be saved. Reload and try again."); return View(vm); }
        TempData["Success"] = "Profile updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult ApplyToTeach([FromServices] InstructorApplicationService applications) =>
        applications.Enabled ? RedirectToAction("Index", "InstructorApplication") : View(new ApplyToTeachViewModel());

    [HttpPost]
    public async Task<IActionResult> ApplyToTeach(ApplyToTeachViewModel vm, [FromServices] InstructorApplicationService applications, CancellationToken ct)
    {
        if (applications.Enabled) return RedirectToAction("Index", "InstructorApplication");
        if (!ModelState.IsValid) return View(vm);
        var result = await _profiles.ApplyToTeachAsync(vm.Bio, ct);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e);
            return View(vm);
        }

        TempData["Success"] = "Application submitted. An administrator will review it.";
        return RedirectToAction(nameof(Index));
    }

    private static ProfileViewModel ToViewModel(ProfileDto p) => new()
    {
        DisplayName = p.DisplayName,
        Email = p.Email,
        Role = p.Role,
        StudentPreferences = p.StudentPreferences,
        InstructorBio = p.InstructorBio,
        ApplicationStatus = p.InstructorApplication.ToString()
    };
}
