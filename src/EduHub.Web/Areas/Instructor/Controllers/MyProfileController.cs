using System.ComponentModel.DataAnnotations;
using EduHub.Services.Profiles;
using EduHub.Services.Exceptions;
using EduHub.Web.Infrastructure;
using EduHub.Web.ViewModels.Instructor;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace EduHub.Web.Areas.Instructor.Controllers;
[ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public sealed class MyProfileController(InstructorPersonalProfileService profiles) : InstructorAreaController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try { var p = await profiles.GetAsync(ct); return View(new InstructorPersonalProfileViewModel {
            Saved=p, DisplayName=p.DisplayName, Title=p.Title, Bio=p.Bio, Expertise=p.Expertise,
            Website=p.Website, LinkedIn=p.LinkedIn, GitHub=p.GitHub }); }
        catch (ForbiddenException) { return Forbid(); }
    }
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(3*1024*1024), RequestFormLimits(MultipartBodyLengthLimit=3*1024*1024)]
    public async Task<IActionResult> Index(InstructorPersonalProfileViewModel vm, CancellationToken ct)
    {
        try { vm.Saved=await profiles.GetAsync(ct); }
        catch (ForbiddenException) { return Forbid(); }
        foreach (var field in new[] { (nameof(vm.Website),vm.Website), (nameof(vm.LinkedIn),vm.LinkedIn), (nameof(vm.GitHub),vm.GitHub) })
            if (!InstructorPersonalProfileService.ValidLink(field.Item2)) ModelState.AddModelError(field.Item1,"Enter a valid HTTPS URL.");
        if (vm.RemovePicture && vm.Picture is not null) ModelState.AddModelError(nameof(vm.Picture),"Choose replacement or removal, not both.");
        if (!ModelState.IsValid) return View(vm);
        try {
            var png=vm.Picture is null ? null : await ProfileAvatarEncoder.EncodeAsync(vm.Picture,ct);
            await profiles.SaveAsync(new(vm.DisplayName,vm.Title,vm.Bio,vm.Expertise,vm.Website,vm.LinkedIn,vm.GitHub),png,vm.RemovePicture,ct);
        }
        catch (ValidationException ex) { ModelState.AddModelError(nameof(vm.Picture),ex.Message); return View(vm); }
        catch (ArgumentException) { ModelState.AddModelError(string.Empty,"Invalid profile values."); return View(vm); }
        catch (ForbiddenException) { return Forbid(); }
        catch (DbUpdateException) { ModelState.AddModelError(string.Empty,"Profile could not be saved. Reload and try again."); return View(vm); }
        TempData["Success"]="Profile updated.";
        return RedirectToAction(nameof(Index));
    }
}
