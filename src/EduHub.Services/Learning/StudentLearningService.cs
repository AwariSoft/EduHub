using System.ComponentModel.DataAnnotations;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Events;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Learning;

public record LibraryCourse(int Id, string Title, int Lessons, int Completed)
{
    public int Percent => Lessons == 0 ? 0 : Completed * 100 / Lessons;
    public string? Instructor { get; init; }
    public bool HasThumbnail { get; init; }
    public bool Started { get; init; }
    public bool CourseCompleted { get; init; }
}
public record LearningLesson(int Id, string Title, string? Description, int Duration, bool Ready,
    bool Completed, bool Bookmarked, int Position, DateTime? LastPlayback, bool HasPoster);
public record LearningSection(int Id, string Title, List<LearningLesson> Lessons);
public record LearningNote(int Id, string Body, int Position);
public record LearningResource(int Id, string Name);
public record LearningPage(LibraryCourse Course, List<LearningSection> Sections, LearningLesson? Current,
    List<LearningNote> Notes, List<LearningResource> Resources, int? Previous, int? Next)
{
    public string? Instructor { get; init; }
    public bool FreeEnrollment { get; init; }
    public bool CourseCompleted { get; init; }
}
public record PlaybackProgress(bool Complete, int Percent);
public record LessonCompleted(int StudentId, int CourseId, int LessonId, DateTime OccurredAtUtc) : IDomainEvent;

public sealed class StudentLearningService(ApplicationDbContext db, IClock clock, IEventPublisher events)
{
    private IQueryable<Enrollment> Accessible(int studentId) => db.Enrollments.Where(e => e.StudentId == studentId
        && !e.Course.IsDeleted && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed));

    private IQueryable<LibraryCourse> Courses(int studentId, int? courseId = null) => Accessible(studentId)
        .Where(e => courseId == null || e.CourseId == courseId)
        .OrderByDescending(e => e.EnrolledAtUtc).Select(e => new LibraryCourse(e.CourseId, e.Course.Title,
            db.Lessons.Count(l => l.Section.CourseId == e.CourseId),
            db.LessonProgresses.Count(p => p.EnrollmentId == e.EnrollmentId && p.Lesson.Section.CourseId == e.CourseId)));

    public Task<List<LibraryCourse>> LibraryAsync(int studentId, CancellationToken ct) => Accessible(studentId).AsNoTracking()
        .OrderByDescending(e => e.EnrolledAtUtc).Select(e => new LibraryCourse(e.CourseId, e.Course.Title,
            db.Lessons.Count(l => l.Section.CourseId == e.CourseId),
            db.LessonProgresses.Count(p => p.EnrollmentId == e.EnrollmentId && p.Lesson.Section.CourseId == e.CourseId))
        {
            Instructor = e.Course.InstructorProfile.User.DisplayName,
            HasThumbnail = e.Course.Status == CourseStatus.Published && e.Course.InstructorProfile.User.IsActive &&
                e.Course.InstructorProfile.ApprovalStatus == InstructorApprovalStatus.Approved &&
                e.Course.ThumbnailPath != null && e.Course.ThumbnailPath.StartsWith("thumb-"),
            Started = db.Set<StudentLessonState>().Any(s => s.EnrollmentId == e.EnrollmentId && s.LastPlaybackUtc != null) ||
                db.LessonProgresses.Any(p => p.EnrollmentId == e.EnrollmentId),
            CourseCompleted = e.Status == EnrollmentStatus.Completed
        }).ToListAsync(ct);

    public async Task<LearningPage?> ReadAsync(int studentId, int courseId, int? lessonId, CancellationToken ct)
    {
        var enrollment = await Accessible(studentId).Where(e => e.CourseId == courseId)
            .Select(e => new { e.EnrollmentId, e.Course.Title, Instructor = e.Course.InstructorProfile.User.DisplayName,
                FreeEnrollment = e.Course.Price == 0m && e.PricePaid == 0m && e.OrderId == null,
                Completed = e.Status == EnrollmentStatus.Completed }).SingleOrDefaultAsync(ct);
        if (enrollment == null) return null;
        var sections = await db.Sections.AsNoTracking().Where(s => s.CourseId == courseId)
            .OrderBy(s => s.OrderIndex).ThenBy(s => s.SectionId)
            .Select(s => new { s.SectionId, s.Title }).ToListAsync(ct);
        var rows = await (from l in db.Lessons where l.Section.CourseId == courseId
            join state in db.Set<StudentLessonState>().Where(x => x.EnrollmentId == enrollment.EnrollmentId)
                on l.LessonId equals state.LessonId into states
            from state in states.DefaultIfEmpty()
            orderby l.Section.OrderIndex, l.SectionId, l.OrderIndex, l.LessonId
            select new { l.SectionId, Lesson = new LearningLesson(l.LessonId, l.Title, l.Description, l.DurationSeconds,
                db.VideoAssets.Any(v => v.LessonId == l.LessonId && v.Status == VideoStatus.Ready && v.VideoBlobName != null),
                db.LessonProgresses.Any(p => p.LessonId == l.LessonId && p.EnrollmentId == enrollment.EnrollmentId),
                state != null && state.Bookmarked, state == null ? 0 : state.PositionSeconds,
                state == null ? null : state.LastPlaybackUtc,
                db.VideoAssets.Any(v => v.LessonId == l.LessonId && v.Status == VideoStatus.Ready && v.PosterBlobName != null)) }).ToListAsync(ct);
        var lessons = rows.Select(r => r.Lesson).ToList();
        var current = lessonId.HasValue ? lessons.Find(l => l.Id == lessonId) :
            lessons.Where(l => !l.Completed && l.LastPlayback.HasValue).OrderByDescending(l => l.LastPlayback).FirstOrDefault()
            ?? lessons.Find(l => !l.Completed) ?? lessons.FirstOrDefault();
        if (lessonId.HasValue && current == null) return null;
        var index = current == null ? -1 : lessons.IndexOf(current);
        var notes = current == null ? [] : await db.Set<StudentLessonNote>()
            .Where(n => n.EnrollmentId == enrollment.EnrollmentId && n.LessonId == current.Id)
            .OrderBy(n => n.PositionSeconds).ThenBy(n => n.Id)
            .Select(n => new LearningNote(n.Id, n.Body, n.PositionSeconds)).ToListAsync(ct);
        var grouped = rows.ToLookup(r => r.SectionId, r => r.Lesson);
        var resources = current == null ? [] : await db.LessonResources.Where(r => r.LessonId == current.Id)
            .OrderBy(r => r.FileName).Select(r => new LearningResource(r.Id, r.FileName)).ToListAsync(ct);
        return new(new(courseId, enrollment.Title, lessons.Count, lessons.Count(l => l.Completed)),
            sections.Select(s => new LearningSection(s.SectionId, s.Title, grouped[s.SectionId].ToList())).ToList(),
            current, notes, resources, index > 0 ? lessons[index - 1].Id : null,
            index >= 0 && index + 1 < lessons.Count ? lessons[index + 1].Id : null)
        { Instructor = enrollment.Instructor, FreeEnrollment = enrollment.FreeEnrollment, CourseCompleted = enrollment.Completed };
    }

    // Serialize writes for this enrollment, including concurrent tabs and refund/revocation updates.
    private async Task<(int EnrollmentId, int Duration)> LockLessonAsync(int studentId, int courseId, int lessonId, CancellationToken ct)
    {
        var access = await db.Enrollments.FromSqlInterpolated(
            $"SELECT * FROM dbo.Enrollment WITH (UPDLOCK, HOLDLOCK) WHERE StudentId = {studentId} AND CourseId = {courseId}")
            .Where(e => !e.Course.IsDeleted && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed))
            .Select(e => new { e.EnrollmentId, Duration = db.Lessons.Where(l => l.Section.CourseId == courseId && l.LessonId == lessonId)
                .Select(l => (int?)l.DurationSeconds).SingleOrDefault() }).SingleOrDefaultAsync(ct);
        if (access?.Duration == null) throw new NotFoundException();
        return (access.EnrollmentId, access.Duration.Value);
    }

    private async Task<StudentLessonState> StateAsync(int enrollmentId, int lessonId, CancellationToken ct)
    {
        var states = db.Set<StudentLessonState>();
        return await states.FindAsync([enrollmentId, lessonId], ct)
            ?? states.Add(new StudentLessonState { EnrollmentId = enrollmentId, LessonId = lessonId }).Entity;
    }

    public async Task<PlaybackProgress> RecordAsync(int studentId, int courseId, int lessonId, int position, bool start, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var (enrollmentId, duration) = await LockLessonAsync(studentId, courseId, lessonId, ct);
        if (position < 0 || duration <= 0 || position > duration ||
            !await db.VideoAssets.AnyAsync(v => v.LessonId == lessonId && v.Status == VideoStatus.Ready && v.VideoBlobName != null, ct))
            throw new ValidationException("Playback is unavailable or the position is outside this lesson.");
        var state = await StateAsync(enrollmentId, lessonId, ct);
        var now = clock.UtcNow;
        var delta = position - state.PositionSeconds;
        // Credit contiguous playback only. A seek may change resume position without granting completion.
        if (!start && state.LastPlaybackUtc is DateTime last && delta > 0 &&
            state.PositionSeconds <= state.WatchedThroughSeconds && delta <= Math.Min(40, Math.Ceiling((now - last).TotalSeconds * 2)))
            state.WatchedThroughSeconds = Math.Max(state.WatchedThroughSeconds, position);
        state.PositionSeconds = position;
        state.LastPlaybackUtc = now;
        var done = await db.LessonProgresses.AnyAsync(p => p.EnrollmentId == enrollmentId && p.LessonId == lessonId, ct);
        var newlyCompleted = !done && (long)state.WatchedThroughSeconds * 10 >= (long)duration * 9;
        if (newlyCompleted)
            db.LessonProgresses.Add(new LessonProgress { EnrollmentId = enrollmentId, LessonId = lessonId, CompletedAtUtc = now });
        await db.SaveChangesAsync(ct);
        var course = await Courses(studentId, courseId).SingleAsync(ct);
        await tx.CommitAsync(ct);
        if (newlyCompleted) await events.PublishAsync(new LessonCompleted(studentId, courseId, lessonId, now), ct);
        return new(done || newlyCompleted, course.Percent);
    }

    public async Task BookmarkAsync(int studentId, int courseId, int lessonId, bool bookmarked, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var (enrollmentId, _) = await LockLessonAsync(studentId, courseId, lessonId, ct);
        (await StateAsync(enrollmentId, lessonId, ct)).Bookmarked = bookmarked;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task SaveNoteAsync(int studentId, int courseId, int lessonId, int? noteId, string? body,
        int position, bool delete, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var (enrollmentId, duration) = await LockLessonAsync(studentId, courseId, lessonId, ct);
        var notes = db.Set<StudentLessonNote>();
        StudentLessonNote note;
        if (noteId.HasValue)
            note = await notes.SingleOrDefaultAsync(n => n.Id == noteId && n.EnrollmentId == enrollmentId && n.LessonId == lessonId, ct)
                ?? throw new NotFoundException();
        else
        {
            if (delete) throw new NotFoundException();
            if (position < 0 || position > duration) throw new ValidationException("Invalid lesson timestamp.");
            note = notes.Add(new StudentLessonNote { EnrollmentId = enrollmentId, LessonId = lessonId,
                PositionSeconds = position, CreatedAtUtc = clock.UtcNow }).Entity;
        }
        if (delete) notes.Remove(note);
        else
        {
            if (string.IsNullOrWhiteSpace(body) || body.Trim().Length > 2000) throw new ValidationException("Enter a note of up to 2000 characters.");
            note.Body = body.Trim();
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
