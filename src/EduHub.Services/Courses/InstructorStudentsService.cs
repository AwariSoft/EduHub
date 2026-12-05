using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Courses;

public sealed record RosterCourse(int Id, string Title, bool Published);
public sealed record RosterEntry(int StudentId, int CourseId, string Name, string Email, string Course,
    DateTime Enrolled, EnrollmentStatus Status, int Done, int Lessons, DateTime? LastCompletion)
{
    public int Percent => Lessons == 0 ? 0 : Math.Clamp((int)Math.Round(100.0 * Done / Lessons), 0, 100);
    public string LearningStatus => Status == EnrollmentStatus.Completed ? "Completed" : Done > 0 ? "In progress" : "Not started";
    public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(s => char.ToUpperInvariant(s[0])));
}
public sealed record InstructorStudentsDto(IReadOnlyList<RosterCourse> Courses, IReadOnlyList<RosterEntry> Rows,
    IReadOnlyList<RosterEntry> Selected, int Total, int Filtered, int Page, int Pages, string Query,
    int? CourseId, string Dates, string Status, int? StudentId);

public sealed class InstructorStudentsService(ApplicationDbContext db, ICourseService courses)
{
    private IQueryable<Enrollment> Access(int owner) => db.Enrollments.AsNoTracking().Where(e =>
        e.Course.InstructorProfileId == owner && !e.Course.IsDeleted &&
        (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed));

    private IQueryable<RosterEntry> Project(IQueryable<Enrollment> rows) => rows.Select(e => new RosterEntry(
        e.StudentId, e.CourseId, e.Student.User.DisplayName, e.Student.User.Email ?? "", e.Course.Title,
        e.EnrolledAtUtc, e.Status,
        db.LessonProgresses.Count(p => p.EnrollmentId == e.EnrollmentId && p.Lesson.Section.CourseId == e.CourseId),
        db.Lessons.Count(l => l.Section.CourseId == e.CourseId),
        db.LessonProgresses.Where(p => p.EnrollmentId == e.EnrollmentId && p.Lesson.Section.CourseId == e.CourseId)
            .Max(p => (DateTime?)p.CompletedAtUtc)));

    public async Task<InstructorStudentsDto> GetAsync(int owner, int? courseId, string? q, string? dates,
        string? status, int page, int? studentId, CancellationToken ct)
    {
        // Existing service checks approved instructor and current-user ownership.
        await courses.ListOwnedAsync(owner, ct);
        if (courseId is > 0) await courses.GetOwnedAsync(owner, courseId.Value, ct);
        else courseId = null;
        var options = await db.Courses.AsNoTracking().Where(c => c.InstructorProfileId == owner && !c.IsDeleted)
            .OrderBy(c => c.Title).ThenBy(c => c.CourseId)
            .Select(c => new RosterCourse(c.CourseId, c.Title, c.Status == CourseStatus.Published && c.InstructorProfile.User.IsActive && c.InstructorProfile.ApprovalStatus == InstructorApprovalStatus.Approved)).ToListAsync(ct);
        var access = Access(owner);
        var total = await access.CountAsync(ct);
        var filtered = access;
        if (courseId.HasValue) filtered = filtered.Where(e => e.CourseId == courseId.Value);
        q = (q ?? "").Trim(); if (q.Length > 120) q = q[..120];
        if (q.Length > 0) filtered = filtered.Where(e => e.Student.User.DisplayName.Contains(q) || (e.Student.User.Email != null && e.Student.User.Email.Contains(q)));
        dates = dates is "30" or "90" ? dates : "";
        if (dates.Length > 0) { var cutoff = DateTime.UtcNow.AddDays(-int.Parse(dates)); filtered = filtered.Where(e => e.EnrolledAtUtc >= cutoff); }
        status = status is "completed" or "progress" or "new" ? status : "";
        filtered = status switch {
            "completed" => filtered.Where(e => e.Status == EnrollmentStatus.Completed),
            "progress" => filtered.Where(e => e.Status == EnrollmentStatus.Active && db.LessonProgresses.Any(p => p.EnrollmentId == e.EnrollmentId && p.Lesson.Section.CourseId == e.CourseId)),
            "new" => filtered.Where(e => e.Status == EnrollmentStatus.Active && !db.LessonProgresses.Any(p => p.EnrollmentId == e.EnrollmentId && p.Lesson.Section.CourseId == e.CourseId)),
            _ => filtered
        };
        var count = await filtered.CountAsync(ct);
        const int size = 6;
        var pages = Math.Max(1, (int)Math.Ceiling(count / (double)size)); page = Math.Clamp(page, 1, pages);
        var rows = await Project(filtered.OrderByDescending(e => e.EnrolledAtUtc).ThenBy(e => e.EnrollmentId).Skip((page - 1) * size).Take(size)).ToListAsync(ct);
        var selected = new List<RosterEntry>();
        if (studentId is > 0) {
            // A caller-supplied ID is never a grant of access. Details are scoped independently.
            selected = await Project(access.Where(e => e.StudentId == studentId.Value).OrderByDescending(e => e.EnrolledAtUtc)).ToListAsync(ct);
            if (selected.Count == 0) throw new NotFoundException();
        } else studentId = null;
        return new InstructorStudentsDto(options, rows, selected, total, count, page, pages, q, courseId, dates, status, studentId);
    }
}
