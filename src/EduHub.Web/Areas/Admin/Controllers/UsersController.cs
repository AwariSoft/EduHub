using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Web.Areas.Admin.Controllers;

public record ManagedUser(int Id,string Name,string Email,bool Active,bool Instructor,DateTime Created,
    int Enrollments,int Courses);

public sealed class UsersController(ApplicationDbContext db,UserManager<ApplicationUser> users,ICurrentUser actor,IClock clock) : AdminAreaController
{
    private IQueryable<ApplicationUser> Managed()
    {
        var roles = from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
            select new { membership.UserId,role.Name };
        return db.ApplicationUsers.Where(u => roles.Any(r => r.UserId == u.Id && (r.Name == Roles.Student || r.Name == Roles.Instructor))
            && !roles.Any(r => r.UserId == u.Id && r.Name == Roles.Admin));
    }

    private IQueryable<ManagedUser> Rows(IQueryable<ApplicationUser> query) => query.AsNoTracking().Select(u =>
        new ManagedUser(u.Id,u.DisplayName,u.Email ?? "",u.IsActive,db.InstructorProfiles.Any(i => i.InstructorProfileId == u.Id
            && i.ApprovalStatus == InstructorApprovalStatus.Approved),u.CreatedAtUtc,
            db.Enrollments.Count(e => e.StudentId == u.Id),db.Courses.Count(c => c.InstructorProfileId == u.Id)));

    [HttpGet]
    public async Task<IActionResult> Index(string? q,bool? active,bool? instructor,int page=1,CancellationToken ct=default)
    {
        if (!ModelState.IsValid) return BadRequest();
        var query = Managed();
        ViewData["TotalManaged"] = await query.CountAsync(ct);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(u => u.DisplayName.Contains(q) || (u.Email != null && u.Email.Contains(q)));
        if (active.HasValue) query = query.Where(u => u.IsActive == active);
        if (instructor.HasValue) query = query.Where(u => db.InstructorProfiles.Any(i => i.InstructorProfileId == u.Id
            && i.ApprovalStatus == InstructorApprovalStatus.Approved) == instructor);
        page = Math.Clamp(page,1,10000);
        ViewData["Page"] = page;
        ViewData["Search"] = q;
        ViewData["Active"] = active;
        ViewData["Instructor"] = instructor;
        return View(await Rows(query.OrderByDescending(u => u.CreatedAtUtc).ThenBy(u => u.Id).Skip((page-1)*25).Take(26)).ToListAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var row = await Rows(Managed().Where(u => u.Id == id)).SingleOrDefaultAsync(ct);
        return row == null ? NotFound() : View(row);
    }

    [HttpPost]
    public async Task<IActionResult> Access(int id,bool active,string? reason,CancellationToken ct)
    {
        if (!ModelState.IsValid || !Request.Form.ContainsKey("active")) return BadRequest();
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000)
        {
            TempData["Error"] = "Enter a reason of up to 1000 characters.";
            return RedirectToAction(nameof(Details),new { id });
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var account = await Managed().SingleOrDefaultAsync(u => u.Id == id,ct);
        if (account == null) return NotFound();
        if (account.IsActive != active)
        {
            account.IsActive = active;
            var result = await users.UpdateSecurityStampAsync(account);
            if (!result.Succeeded)
            {
                TempData["Error"] = "The account changed. Reload and retry.";
                return RedirectToAction(nameof(Details),new { id });
            }
            db.Add(new AdminAuditEntry { ActorId=actor.UserId!.Value,Action=active ? "reactivate" : "deactivate",
                Subject="User:" + id,Reason=reason.Trim(),OccurredAtUtc=clock.UtcNow });
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        TempData["Success"] = active ? "Account active." : "Account inactive.";
        return RedirectToAction(nameof(Details),new { id });
    }
}
