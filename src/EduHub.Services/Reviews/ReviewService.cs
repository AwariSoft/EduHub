using System.ComponentModel.DataAnnotations;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Reviews;

public record ReviewItem(int Id, int StudentId, string Author, int Stars, string Body, DateTime Updated, int Votes, bool Voted);
public record ReviewPanel(int CourseId, List<ReviewItem> Items, ReviewItem? Own, bool Eligible, int Total,
    Dictionary<int,int> Distribution, int Page, string Sort);

public sealed class ReviewService(ApplicationDbContext db, IClock clock)
{
    private IQueryable<Enrollment> Eligible(int studentId, int courseId) =>
        db.Enrollments.Where(e => e.StudentId == studentId && e.CourseId == courseId &&
            (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed) &&
            e.Course.InstructorProfileId != studentId && e.Course.Status == CourseStatus.Published &&
            db.Lessons.Any(l => l.Section.CourseId == courseId) &&
            db.LessonProgresses.Count(p => p.EnrollmentId == e.EnrollmentId && p.Lesson.Section.CourseId == courseId) * 5 >=
            db.Lessons.Count(l => l.Section.CourseId == courseId));

    public async Task<ReviewPanel> ReadAsync(int courseId, int? viewer, int page, string? sort, CancellationToken ct)
    {
        var reviews = db.Set<CourseReview>().AsNoTracking().Where(r => r.CourseId == courseId);
        var counts = await reviews.GroupBy(r => r.Stars).Select(g => new { Stars = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Stars,g => g.Count,ct);
        var total = counts.Values.Sum();
        page = Math.Clamp(page,1,Math.Max(1,(total+9)/10));
        var rows = reviews.Where(r => r.StudentId == viewer).Select(r => new ReviewItem(r.Id,r.StudentId,r.Student.User.DisplayName,r.Stars,r.Body,
            r.UpdatedAtUtc,r.Votes.Count,r.Votes.Any(v => v.UserId == viewer)));
        var ordered = sort == "helpful" ? reviews.OrderByDescending(r => r.Votes.Count).ThenByDescending(r => r.Id) :
            reviews.OrderByDescending(r => r.UpdatedAtUtc).ThenByDescending(r => r.Id);
        var items = await ordered.Skip((page-1)*10).Take(10).Select(r => new ReviewItem(r.Id,r.StudentId,r.Student.User.DisplayName,
            r.Stars,r.Body,r.UpdatedAtUtc,r.Votes.Count,r.Votes.Any(v => v.UserId == viewer))).ToListAsync(ct);
        var own = viewer.HasValue ? await rows.SingleOrDefaultAsync(ct) : null;
        return new(courseId,items,own,viewer.HasValue && await Eligible(viewer.Value,courseId).AnyAsync(ct),total,counts,page,
            sort == "helpful" ? "helpful" : "newest");
    }

    private async Task<Course> LockAsync(int courseId, CancellationToken ct) =>
        await db.Courses.FromSqlInterpolated($"SELECT * FROM dbo.Course WITH (UPDLOCK,HOLDLOCK) WHERE CourseId={courseId}")
            .SingleOrDefaultAsync(c => c.Status == CourseStatus.Published,ct) ?? throw new NotFoundException();

    private async Task AggregateAsync(Course course, CancellationToken ct)
    {
        var stats = await db.Set<CourseReview>().Where(r => r.CourseId == course.CourseId).GroupBy(r => r.CourseId)
            .Select(g => new { Count = g.Count(), Average = g.Average(r => (decimal)r.Stars) }).SingleOrDefaultAsync(ct);
        course.ReviewCount = stats?.Count ?? 0;
        course.AverageRating = stats?.Average ?? 0m;
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveAsync(int studentId,int courseId,int stars,string? body,CancellationToken ct)
    {
        if (stars is < 1 or > 5 || string.IsNullOrWhiteSpace(body) || body.Trim().Length > 2000)
            throw new ValidationException("Choose one to five stars and write a review of up to 2000 characters.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var course = await LockAsync(courseId,ct);
        if (!await Eligible(studentId,courseId).AnyAsync(ct)) throw new ForbiddenException("Complete at least 20% of this course to review it.");
        var review = await db.Set<CourseReview>().SingleOrDefaultAsync(r => r.StudentId == studentId && r.CourseId == courseId,ct)
            ?? db.Add(new CourseReview { StudentId = studentId,CourseId = courseId }).Entity;
        review.Stars = stars;
        review.Body = body.Trim();
        review.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await AggregateAsync(course,ct);
        await tx.CommitAsync(ct);
    }

    public async Task RemoveAsync(int actor,int courseId,int id,bool moderator,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var course = await LockAsync(courseId,ct);
        var review = await db.Set<CourseReview>().SingleOrDefaultAsync(r => r.Id == id && r.CourseId == courseId &&
            (moderator || r.StudentId == actor),ct) ?? throw new NotFoundException();
        db.Remove(review);
        await db.SaveChangesAsync(ct);
        await AggregateAsync(course,ct);
        await tx.CommitAsync(ct);
    }

    public async Task VoteAsync(int actor,int courseId,int id,bool helpful,CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(courseId,ct);
        var author = await db.Set<CourseReview>().Where(r => r.Id == id && r.CourseId == courseId)
            .Select(r => (int?)r.StudentId).SingleOrDefaultAsync(ct) ?? throw new NotFoundException();
        if (actor == author) throw new ForbiddenException("You cannot vote on your own review.");
        var votes = db.Set<ReviewVote>();
        var vote = await votes.FindAsync([id,actor],ct);
        if (helpful && vote == null) votes.Add(new ReviewVote { ReviewId=id,UserId=actor });
        if (!helpful && vote != null) votes.Remove(vote);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
