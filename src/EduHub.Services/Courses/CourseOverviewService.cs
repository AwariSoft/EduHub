using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Courses;

public sealed record CourseOverviewDto(CourseDetailDto Course, string Category, DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc, bool IsPublic, int Students, int Completed, int Sections, int Lessons,
    long DurationSeconds, int VideoLessons, int Resources, IReadOnlyList<InstructorEarningsDto> Earnings)
{
    public int? CompletionPercent => Students == 0 ? null : (int)Math.Round(100.0 * Completed / Students, MidpointRounding.AwayFromZero);
}

public sealed class CourseOverviewService(ApplicationDbContext db, ICourseService courses)
{
    public async Task<CourseOverviewDto> GetAsync(int instructorId, int courseId, CancellationToken ct = default)
    {
        // Reuse the approved-instructor and owner-scoped guard before querying any metrics.
        var detail = await courses.GetOwnedAsync(instructorId, courseId, ct);
        var course = await db.Courses.AsNoTracking().Where(c => c.CourseId == courseId && c.InstructorProfileId == instructorId)
            .Select(c => new { Category = c.Category.Name, c.CreatedAtUtc, c.UpdatedAtUtc,
                IsPublic = c.Status == CourseStatus.Published && c.InstructorProfile.User.IsActive &&
                    c.InstructorProfile.ApprovalStatus == InstructorApprovalStatus.Approved })
            .SingleOrDefaultAsync(ct) ?? throw new NotFoundException();
        var access = db.Enrollments.AsNoTracking().Where(e => e.CourseId == courseId &&
            e.Course.InstructorProfileId == instructorId &&
            (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed));
        var enrollmentCounts = await access.GroupBy(e => e.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var students = enrollmentCounts.Sum(x => x.Count);
        var completed = enrollmentCounts.Where(x => x.Status == EnrollmentStatus.Completed).Sum(x => x.Count);
        var sections = db.Sections.AsNoTracking().Where(s => s.CourseId == courseId && s.Course.InstructorProfileId == instructorId);
        var lessons = db.Lessons.AsNoTracking().Where(l => l.Section.CourseId == courseId && l.Section.Course.InstructorProfileId == instructorId);
        var sectionCount = await sections.CountAsync(ct);
        var lessonCount = await lessons.CountAsync(ct);
        var duration = await lessons.SumAsync(l => (long?)l.DurationSeconds, ct) ?? 0;
        var videoCount = await lessons.CountAsync(l =>
            db.VideoAssets.Any(v => v.LessonId == l.LessonId && v.Status == VideoStatus.Ready && v.VideoBlobName != null && v.VideoBlobName != "") ||
            (l.VideoUrl != null && l.VideoUrl.StartsWith("https://")), ct);
        var resourceCount = await db.LessonResources.AsNoTracking().CountAsync(r => r.Lesson.Section.CourseId == courseId &&
            r.Lesson.Section.Course.InstructorProfileId == instructorId, ct);
        // Financial snapshots: never multiply current price by enrollment count, and never mix currencies.
        var credits = db.OrderItems.AsNoTracking().Where(i => i.CourseId == courseId && i.InstructorProfileId == instructorId &&
            (i.Order.Status == OrderStatus.Paid || i.Order.Status == OrderStatus.PartiallyRefunded || i.Order.Status == OrderStatus.Refunded))
            .Select(i => new { i.Order.Currency, Amount = i.InstructorEarning });
        var debits = db.OrderItemRefunds.AsNoTracking().Where(r => r.OrderItem.CourseId == courseId && r.OrderItem.InstructorProfileId == instructorId &&
            (r.OrderItem.Order.Status == OrderStatus.Paid || r.OrderItem.Order.Status == OrderStatus.PartiallyRefunded || r.OrderItem.Order.Status == OrderStatus.Refunded))
            .Select(r => new { r.OrderRefund.Currency, Amount = -r.InstructorEarningReversed });
        var totals = await credits.Concat(debits).GroupBy(x => x.Currency)
            .Select(g => new { Currency = g.Key, Amount = g.Sum(x => x.Amount) }).OrderBy(x => x.Currency).ToListAsync(ct);
        return new CourseOverviewDto(detail, course.Category, course.CreatedAtUtc, course.UpdatedAtUtc, course.IsPublic,
            students, completed, sectionCount, lessonCount, duration, videoCount, resourceCount,
            totals.Select(x => new InstructorEarningsDto(x.Currency, x.Amount)).ToList());
    }
    public async Task<IReadOnlyList<DetailSection>> CurriculumAsync(int owner, int id, CancellationToken ct)
    {
        await courses.GetOwnedAsync(owner, id, ct);
        return await db.Sections.AsNoTracking().Where(s => s.CourseId == id && s.Course.InstructorProfileId == owner)
            .OrderBy(s => s.OrderIndex).ThenBy(s => s.SectionId)
            .Select(s => new DetailSection(s.Title, s.Lessons.OrderBy(l => l.OrderIndex).ThenBy(l => l.LessonId)
                .Select(l => new DetailLesson(l.Title, l.DurationSeconds, db.VideoAssets.Any(v => v.LessonId == l.LessonId && v.Status == VideoStatus.Ready && v.VideoBlobName != null && v.VideoBlobName != "") || (l.VideoUrl != null && l.VideoUrl.StartsWith("https://")), db.LessonResources.Count(r => r.LessonId == l.LessonId))).ToList())).ToListAsync(ct);
    }
    private IQueryable<Enrollment> Access(int owner, int id) => db.Enrollments.AsNoTracking().Where(e => e.CourseId == id && e.Course.InstructorProfileId == owner && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed));
    public async Task<DetailRoster> StudentsAsync(int owner, int id, string? q, string? status, int page, CancellationToken ct)
    {
        var course = await courses.GetOwnedAsync(owner, id, ct);
        var access = Access(owner, id);
        var lessons = await db.Lessons.CountAsync(l => l.Section.CourseId == id, ct);
        var rows = access.Select(e => new { e.EnrollmentId, Name = e.Student.User.DisplayName, Email = e.Student.User.Email ?? "", e.EnrolledAtUtc, e.Status, Done = db.LessonProgresses.Count(p => p.EnrollmentId == e.EnrollmentId && p.Lesson.Section.CourseId == id) });
        var total = await rows.CountAsync(ct);
        var completed = await rows.CountAsync(e => e.Status == EnrollmentStatus.Completed, ct);
        var started = await rows.CountAsync(e => e.Status == EnrollmentStatus.Active && e.Done > 0, ct);
        q = (q ?? "").Trim(); if (q.Length > 120) q = q[..120];
        if (q.Length > 0) rows = rows.Where(e => e.Name.Contains(q) || e.Email.Contains(q));
        rows = status switch { "completed" => rows.Where(e => e.Status == EnrollmentStatus.Completed), "progress" => rows.Where(e => e.Status == EnrollmentStatus.Active && e.Done > 0), "new" => rows.Where(e => e.Status == EnrollmentStatus.Active && e.Done == 0), _ => rows };
        var count = await rows.CountAsync(ct); const int size = 10;
        var pages = Math.Max(1, (int)Math.Ceiling(count / (double)size)); page = Math.Clamp(page, 1, pages);
        var data = await rows.OrderByDescending(e => e.EnrolledAtUtc).ThenBy(e => e.EnrollmentId).Skip((page-1)*size).Take(size).ToListAsync(ct);
        return new DetailRoster(id, course.Title, total, completed, started, total-completed-started, count, page, pages, q, status ?? "", data.Select(e => new DetailStudent(e.Name, e.Email, e.EnrolledAtUtc, e.Status == EnrollmentStatus.Completed ? 100 : lessons == 0 ? 0 : Math.Min(100, (int)Math.Round(100.0*e.Done/lessons)), e.Status == EnrollmentStatus.Completed ? "Completed" : e.Done > 0 ? "In progress" : "Not started")).ToList());
    }
    public async Task<DetailAnalytics> AnalyticsAsync(int owner, int id, CancellationToken ct)
    {
        var overview = await GetAsync(owner, id, ct);
        var access = Access(owner, id);
        var monthly = await access.GroupBy(e => new { e.EnrolledAtUtc.Year, e.EnrolledAtUtc.Month }).Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() }).OrderBy(g => g.Year).ThenBy(g => g.Month).ToListAsync(ct);
        var started = await access.CountAsync(e => e.Status == EnrollmentStatus.Active && db.LessonProgresses.Any(p => p.EnrollmentId == e.EnrollmentId && p.Lesson.Section.CourseId == id), ct);
        var credits = await db.OrderItems.AsNoTracking().Where(i => i.CourseId == id && i.InstructorProfileId == owner && (i.Order.Status == OrderStatus.Paid || i.Order.Status == OrderStatus.PartiallyRefunded || i.Order.Status == OrderStatus.Refunded)).GroupBy(i => new { i.Order.Currency, Year = (i.Order.PaidAtUtc ?? i.Order.CreatedAtUtc).Year, Month = (i.Order.PaidAtUtc ?? i.Order.CreatedAtUtc).Month }).Select(g => new { g.Key.Currency, g.Key.Year, g.Key.Month, Amount = g.Sum(i => i.InstructorEarning) }).ToListAsync(ct);
        var refunds = await db.OrderItemRefunds.AsNoTracking().Where(r => r.OrderItem.CourseId == id && r.OrderItem.InstructorProfileId == owner && (r.OrderItem.Order.Status == OrderStatus.Paid || r.OrderItem.Order.Status == OrderStatus.PartiallyRefunded || r.OrderItem.Order.Status == OrderStatus.Refunded)).GroupBy(r => new { r.OrderRefund.Currency, r.OrderRefund.CreatedAtUtc.Year, r.OrderRefund.CreatedAtUtc.Month }).Select(g => new { g.Key.Currency, g.Key.Year, g.Key.Month, Amount = -g.Sum(r => r.InstructorEarningReversed) }).ToListAsync(ct);
        var revenue = credits.Concat(refunds).GroupBy(x => new { x.Currency, x.Year, x.Month }).OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month).Select(g => new DetailRevenue(g.Key.Currency, new DateTime(g.Key.Year,g.Key.Month,1).ToString("MMM yyyy"),g.Sum(x=>x.Amount))).ToList();
        var sectionRows = await db.Sections.AsNoTracking().Where(s => s.CourseId == id).OrderBy(s => s.OrderIndex).Select(s => new { s.SectionId, s.Title, Count = s.Lessons.Count }).ToListAsync(ct);
        var sectionStats = new List<DetailSectionCompletion>();
        foreach (var section in sectionRows)
        {
            var done = section.Count == 0 ? 0 : await access.CountAsync(e => db.LessonProgresses.Count(p => p.EnrollmentId == e.EnrollmentId && p.Lesson.SectionId == section.SectionId) == section.Count, ct);
            sectionStats.Add(new DetailSectionCompletion(section.Title, overview.Students == 0 || section.Count == 0 ? null : (int)Math.Round(100.0*done/overview.Students)));
        }
        return new DetailAnalytics(overview, started, overview.Students-overview.Completed-started, monthly.Select(x => new DetailMonth(new DateTime(x.Year,x.Month,1).ToString("MMM yyyy"),x.Count)).ToList(),revenue,sectionStats);
    }
}
public sealed record DetailLesson(string Title,int Seconds,bool HasVideo,int Resources);
public sealed record DetailSection(string Title,IReadOnlyList<DetailLesson> Lessons);
public sealed record DetailStudent(string Name,string Email,DateTime Enrolled,int Percent,string Status);
public sealed record DetailRoster(int CourseId,string Title,int Total,int Completed,int Started,int NotStarted,int Filtered,int Page,int Pages,string Query,string Status,IReadOnlyList<DetailStudent> Rows);
public sealed record DetailMonth(string Label,int Count);
public sealed record DetailRevenue(string Currency,string Label,decimal Amount);
public sealed record DetailSectionCompletion(string Title,int? Percent);
public sealed record DetailAnalytics(CourseOverviewDto Overview,int Started,int NotStarted,IReadOnlyList<DetailMonth> Months,IReadOnlyList<DetailRevenue> Revenue,IReadOnlyList<DetailSectionCompletion> Sections);
