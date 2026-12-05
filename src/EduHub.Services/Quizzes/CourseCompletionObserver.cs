using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Events;
using EduHub.Services.Learning;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Quizzes;

public sealed class CourseCompletionObserver(ApplicationDbContext db, IEventPublisher events) :
    IEventObserver<LessonCompleted>, IEventObserver<QuizPassed>
{
    public Task OnEventAsync(LessonCompleted e, CancellationToken ct) => EvaluateAsync(e.StudentId,e.CourseId,e.OccurredAtUtc,ct);
    public Task OnEventAsync(QuizPassed e, CancellationToken ct) => EvaluateAsync(e.StudentId,e.CourseId,e.OccurredAtUtc,ct);

    private async Task EvaluateAsync(int studentId, int courseId, DateTime now, CancellationToken ct)
    {
        var changed = await Eligible(db, courseId).Where(e => e.StudentId == studentId && e.Status == EnrollmentStatus.Active)
            .ExecuteUpdateAsync(u => u.SetProperty(e => e.Status, EnrollmentStatus.Completed).SetProperty(e => e.CompletedAtUtc, now), ct);
        if (changed == 1) await events.PublishAsync(new CourseCompleted(studentId,courseId,now),ct);
    }

    internal static IQueryable<Enrollment> Eligible(ApplicationDbContext db, int courseId)
    {
        var lessons = db.Lessons.Where(l => l.Section.CourseId == courseId);
        return db.Enrollments.Where(e => e.CourseId == courseId && !e.Course.IsDeleted && lessons.Any()
            && !lessons.Any(l => !db.LessonProgresses.Any(p => p.EnrollmentId == e.EnrollmentId && p.LessonId == l.LessonId))
            && !db.Set<Quiz>().Any(q => q.CourseId == courseId && q.IsRequired &&
                !db.Set<QuizAttempt>().Any(a => a.QuizId == q.Id && a.EnrollmentId == e.EnrollmentId && a.Passed && a.SubmittedAtUtc != null)));
    }
}
