using System.Security.Claims;
using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Authorization;

/// <summary>Instructor access depends on the current account, role and approved profile, not merely a cookie claim.</summary>
public sealed class ApprovedInstructorRequirement : IAuthorizationRequirement { }

public sealed class ApprovedInstructorHandler(ApplicationDbContext db) : AuthorizationHandler<ApprovedInstructorRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ApprovedInstructorRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true || !context.User.IsInRole(Roles.Instructor) ||
            !int.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) || id <= 0)
            return;

        var ct = context.Resource is HttpContext http ? http.RequestAborted : CancellationToken.None;
        // A database query on every evaluation deliberately avoids stale approval/role caches.
        // Legacy approved profiles remain valid without a new verification application.
        var eligible = await db.InstructorProfiles.AsNoTracking().AnyAsync(p =>
            p.InstructorProfileId == id && p.ApprovalStatus == InstructorApprovalStatus.Approved &&
            p.User.IsActive && p.User.EmailConfirmed &&
            db.UserRoles.Any(ur => ur.UserId == id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Instructor)), ct);
        if (eligible) context.Succeed(requirement);
    }
}
