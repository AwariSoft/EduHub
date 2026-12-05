using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Web.Controllers;

public sealed class CourseThumbnailsController(ApplicationDbContext db, ICurrentUser me, CourseThumbnailStore storage) : Controller
{
    [HttpGet("/course-thumbnails/{id:int}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Show(int id, CancellationToken ct)
    {
        var admin = User.IsInRole(Roles.Admin);
        var instructor = User.IsInRole(Roles.Instructor);
        var userId = me.UserId;
        var key = await db.Courses.AsNoTracking().Where(c => c.CourseId == id && !c.IsDeleted &&
            (admin || (c.InstructorProfile.User.IsActive && c.InstructorProfile.ApprovalStatus == InstructorApprovalStatus.Approved &&
              (c.Status == CourseStatus.Published || (instructor && c.InstructorProfileId == userId)))))
            .Select(c => c.ThumbnailPath).SingleOrDefaultAsync(ct);
        var path = storage.Resolve(key);
        if (path is null || !System.IO.File.Exists(path)) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(path, "image/png");
    }
}
