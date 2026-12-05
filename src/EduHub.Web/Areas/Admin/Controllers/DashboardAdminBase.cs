using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Services.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = Policies.AdminOnly)]
public abstract class AdminAreaController : Controller { }

public class DashboardController : AdminAreaController
{
    private readonly IProfileService _profiles;
    private readonly ICurrentUser _me;

    public DashboardController(IProfileService profiles, ICurrentUser me)
    {
        _profiles = profiles;
        _me = me;
    }

    public async Task<IActionResult> Index([FromServices] ApplicationDbContext db, CancellationToken ct)
    {
        ViewData["Students"] = await db.StudentProfiles.CountAsync(p => p.User.IsActive,ct);
        ViewData["Instructors"] = await db.InstructorProfiles.CountAsync(p => p.ApprovalStatus == InstructorApprovalStatus.Approved && p.User.IsActive,ct);
        ViewData["Pending"] = await db.Courses.CountAsync(c => c.Status == CourseStatus.PendingApproval,ct);
        ViewData["Payments"] = await db.Orders.CountAsync(o => o.PaidAtUtc != null && o.Total > 0,ct);
        ViewData["TotalUsers"] = await db.ApplicationUsers.CountAsync(ct);
        ViewData["TotalStudents"] = await db.StudentProfiles.CountAsync(ct);
        ViewData["TotalInstructors"] = await db.InstructorProfiles.CountAsync(ct);
        ViewData["TotalCourses"] = await db.Courses.CountAsync(ct);
        ViewData["TotalPayments"] = await db.Orders.CountAsync(ct);
        ViewData["RecentCourses"] = await db.Courses.AsNoTracking().Where(x => x.Status == CourseStatus.PendingApproval).OrderByDescending(x => x.UpdatedAtUtc).ThenBy(x => x.CourseId).Take(3).Select(x => new EduHub.Services.Courses.ApprovalRow(x.CourseId,x.Title,x.InstructorProfile.User.DisplayName,x.Status,x.UpdatedAtUtc,x.Category.Name,x.Price,x.ThumbnailPath != null)).ToListAsync(ct);
        ViewData["RecentUsers"] = await db.ApplicationUsers.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id).Take(3).Select(x => new AdminRecentUser(x.DisplayName,x.Email ?? "",x.CreatedAtUtc,x.IsActive)).ToListAsync(ct);
        ViewData["RecentPayments"] = await db.Orders.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.OrderId).Take(3).Select(x => new PaymentRow(x.OrderId,x.ReceiptNumber,x.Student.User.DisplayName,x.Status,x.Currency,x.Total,x.RefundedTotal,x.CreatedAtUtc,x.PaidAtUtc)).ToListAsync(ct);
        return View(await _profiles.GetAsync(_me.UserId!.Value, ct));
    }
}

public record AdminRecentUser(string Name,string Email,DateTime Created,bool Active);
