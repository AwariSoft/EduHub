using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Courses;

/// <summary>Non-public information may be edited. Learning content with any enrollment or order history
/// is protected until versioned course revisions are supported.</summary>
public static class CourseEditingPolicy
{
    public static bool CanEditInformation(CourseStatus status) =>
        status is CourseStatus.Draft or CourseStatus.Rejected or CourseStatus.Unpublished;

    public static bool CanEditContent(CourseStatus status, bool hasHistory) =>
        CanEditInformation(status) && !hasHistory;

    public static async Task<bool> HasHistoryAsync(ApplicationDbContext db, int courseId, CancellationToken ct) =>
        await db.Enrollments.IgnoreQueryFilters().AnyAsync(e => e.CourseId == courseId, ct) ||
        await db.OrderItems.IgnoreQueryFilters().AnyAsync(i => i.CourseId == courseId, ct);
}
