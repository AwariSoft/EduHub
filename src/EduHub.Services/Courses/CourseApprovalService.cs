using System.ComponentModel.DataAnnotations;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Courses;

public record ApprovalRow(int Id, string Title, string Instructor, CourseStatus Status, DateTime Updated, string? Category = null, decimal Price = 0, bool HasThumbnail = false);
public record ApprovalLesson(int Id, string Section, string Title, bool VideoReady, int DurationSeconds = 0);
public record ApprovalDetail(ApprovalRow Course, string Description, decimal Price, byte[] Version,
    List<ApprovalLesson> Lessons, List<AdminAuditEntry> History, string? ShortDescription = null, string? Language = null, string? InstructorBio = null, int InstructorId = 0);

public sealed class CourseApprovalService(ApplicationDbContext db, ICourseService courses, IClock clock)
{
    private IQueryable<Course> Query(string? search, CourseStatus? status)
    {
        var query = db.Courses.AsNoTracking();
        if (status.HasValue) query = query.Where(c => c.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c => c.Title.Contains(search) || c.InstructorProfile.User.DisplayName.Contains(search));
        return query;
    }

    public Task<List<ApprovalRow>> ListAsync(string? search, CourseStatus? status, int page, CancellationToken ct, DateTime? since = null)
    {
        var query = Query(search,status);
        if (since is DateTime start) query = query.Where(c => c.UpdatedAtUtc >= start);
        return query.OrderByDescending(c => c.UpdatedAtUtc).ThenBy(c => c.CourseId)
            .Skip((Math.Clamp(page,1,10000)-1)*25).Take(26).Select(c =>
                new ApprovalRow(c.CourseId,c.Title,c.InstructorProfile.User.DisplayName,c.Status,c.UpdatedAtUtc,c.Category.Name,c.Price,c.ThumbnailPath != null)).ToListAsync(ct);
    }

    public async Task<ApprovalDetail?> DetailAsync(int id, CancellationToken ct)
    {
        var page = await Query(null,null).Where(c => c.CourseId == id)
            .Select(c => new { Row = new ApprovalRow(c.CourseId,c.Title,c.InstructorProfile.User.DisplayName,c.Status,c.UpdatedAtUtc,c.Category.Name,c.Price,c.ThumbnailPath != null),
                c.Description,c.Price,c.RowVersion,c.ShortDescription,c.Language,InstructorBio=c.InstructorProfile.Bio,c.InstructorProfileId }).SingleOrDefaultAsync(ct);
        if (page == null) return null;
        var lessons = await db.Lessons.Where(l => l.Section.CourseId == id)
            .OrderBy(l => l.Section.OrderIndex).ThenBy(l => l.OrderIndex)
            .Select(l => new ApprovalLesson(l.LessonId,l.Section.Title,l.Title,db.VideoAssets.Any(v => v.LessonId == l.LessonId && v.Status == VideoStatus.Ready && v.VideoBlobName != null),l.DurationSeconds))
            .ToListAsync(ct);
        return new(page.Row,page.Description,page.Price,page.RowVersion,lessons,await HistoryAsync(id,ct),page.ShortDescription,page.Language,page.InstructorBio,page.InstructorProfileId);
    }

    public Task<List<AdminAuditEntry>> HistoryAsync(int id,CancellationToken ct) => db.Set<AdminAuditEntry>()
        .AsNoTracking().Where(e => e.Subject == "Course:" + id).OrderByDescending(e => e.Id).Take(50).ToListAsync(ct);

    private async Task<Course> LockAsync(int id,CancellationToken ct)
    {
        var course = await db.Courses.FromSqlInterpolated($"SELECT * FROM dbo.Course WITH (UPDLOCK,HOLDLOCK) WHERE CourseId={id}")
            .SingleOrDefaultAsync(ct) ?? throw new NotFoundException();
        // Save & Submit can have a tracked instance from the preceding information save.
        await db.Entry(course).ReloadAsync(ct);
        if (course.IsDeleted) throw new NotFoundException();
        return course;
    }

    public async Task<IReadOnlyList<string>> ReadinessAsync(int owner, int id, CancellationToken ct)
    {
        await courses.GetOwnedAsync(owner, id, ct);
        var thumbnail = await db.Courses.AsNoTracking().Where(c => c.CourseId == id)
            .Select(c => c.ThumbnailPath).SingleAsync(ct);
        return await MissingRequirementsAsync(id, thumbnail, ct);
    }

    private async Task<IReadOnlyList<string>> MissingRequirementsAsync(int id, string? thumbnail, CancellationToken ct)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(thumbnail)) missing.Add("Add a course thumbnail.");
        if (!await db.VideoAssets.AnyAsync(v => v.Lesson.Section.CourseId == id && v.Status == VideoStatus.Ready && v.VideoBlobName != null, ct))
            missing.Add("Add at least one lesson with a processed video.");
        if (await db.Set<Quiz>().AnyAsync(q => q.CourseId == id && q.IsRequired && !q.Questions.Any(), ct))
            missing.Add("Add questions to every required quiz before submitting.");
        return missing;
    }

    public async Task SubmitAsync(int owner,int id,string transition,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var course = await LockAsync(id,ct);
        await courses.GetOwnedAsync(owner,id,ct);
        switch (transition,course.Status)
        {
            case ("delete", CourseStatus.Draft):
                if (await db.Enrollments.IgnoreQueryFilters().AnyAsync(e => e.CourseId == id,ct)
                    || await db.OrderItems.IgnoreQueryFilters().AnyAsync(i => i.CourseId == id,ct))
                    throw new ValidationException("You can only delete drafts without enrollment or order history.");
                course.IsDeleted = true;
                break;
            case ("revise",CourseStatus.Rejected):
            case ("withdraw",CourseStatus.PendingApproval):
                course.Status = course.PublishedAtUtc.HasValue || await CourseEditingPolicy.HasHistoryAsync(db, id, ct)
                    ? CourseStatus.Unpublished : CourseStatus.Draft;
                break;
            case ("unpublish",CourseStatus.Published):
                course.Status = CourseStatus.Unpublished;
                break;
            case ("submit",CourseStatus.Draft or CourseStatus.Rejected or CourseStatus.Unpublished):
                var missing = await MissingRequirementsAsync(id, course.ThumbnailPath, ct);
                if (missing.Count > 0) throw new ValidationException(string.Join(" ", missing));
                course.Status = CourseStatus.PendingApproval;
                break;
            default:
                throw new ValidationException("This action is unavailable for the current course status.");
        }
        await SaveAsync(course,owner,transition,null,ct);
        await tx.CommitAsync(ct);
    }

    public async Task DecideAsync(int actor,int id,byte[]? version,string decision,string? reason,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var course = await LockAsync(id,ct);
        if (version == null || !version.AsSpan().SequenceEqual(course.RowVersion))
            throw new ValidationException("The course changed. Review the current submission before deciding.");
        reason = reason?.Trim();
        if (reason?.Length > 1000 || (decision == "reject" && string.IsNullOrWhiteSpace(reason)))
            throw new ValidationException("Provide a rejection reason of up to 1000 characters.");
        course.Status = (decision,course.Status) switch
        {
            ("approve",CourseStatus.PendingApproval) => CourseStatus.Published,
            ("reject",CourseStatus.PendingApproval) => CourseStatus.Rejected,
            ("unpublish",CourseStatus.Published) => CourseStatus.Unpublished,
            _ => throw new ValidationException("This decision is unavailable for the current course status.")
        };
        if (decision == "approve") course.PublishedAtUtc = clock.UtcNow;
        db.Notifications.Add(new Notification { UserId=course.InstructorProfileId,Type=NotificationType.Approval,
            Title=decision switch { "approve" => "Course approved", "reject" => "Course rejected", _ => "Course unpublished" },
            Body=reason ?? course.Title,LinkUrl=$"/Instructor/Courses/Edit/{id}",CreatedAtUtc=clock.UtcNow });
        await SaveAsync(course,actor,decision,reason,ct);
        await tx.CommitAsync(ct);
    }

    private Task SaveAsync(Course course,int actor,string action,string? reason,CancellationToken ct)
    {
        course.UpdatedAtUtc = clock.UtcNow;
        db.Add(new AdminAuditEntry { ActorId=actor,Action=action,Subject="Course:" + course.CourseId,Reason=reason,OccurredAtUtc=clock.UtcNow });
        return db.SaveChangesAsync(ct);
    }
}
