using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Events;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Notifications;

/// <summary>The only writer of Notification rows. Runs after the originating change has committed.</summary>
public sealed class NotificationObserver :
    IEventObserver<Learning.LessonCompleted>,
    IEventObserver<Quizzes.CourseCompleted>,
    IEventObserver<EnrollmentCreated>,
    IEventObserver<QaAnswerPosted>,
    IEventObserver<AnnouncementPublished>
{
    private const int MaxTitle = 256;
    private const int MaxBody = 1000;
    private const int MaxLink = 512;

    private readonly ApplicationDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;

    public NotificationObserver(ApplicationDbContext db, IUnitOfWork uow, IClock clock)
    {
        _db = db;
        _uow = uow;
        _clock = clock;
    }

    public async Task OnEventAsync(EnrollmentCreated domainEvent, CancellationToken ct)
    {
        Add(domainEvent.StudentId, NotificationType.Enrollment,
            $"Enrolled in {domainEvent.CourseTitle}", "You now have access to this course.", "/Student/Dashboard");
        await _uow.SaveChangesAsync(ct);
    }

    public async Task OnEventAsync(Learning.LessonCompleted lesson, CancellationToken ct)
    {
        Add(lesson.StudentId, NotificationType.LessonCompleted, "Lesson completed",
            "Your learning progress has been saved.", $"/Student/Learning/Course?courseId={lesson.CourseId}&lessonId={lesson.LessonId}");
        await _uow.SaveChangesAsync(ct);
    }

    public async Task OnEventAsync(Quizzes.CourseCompleted course, CancellationToken ct)
    {
        Add(course.StudentId, NotificationType.CourseCompleted, "Course completed",
            "You completed the lessons and passed all required quizzes.", $"/Student/Learning/Course?courseId={course.CourseId}");
        await _uow.SaveChangesAsync(ct);
    }

    public async Task OnEventAsync(QaAnswerPosted domainEvent, CancellationToken ct)
    {
        Add(domainEvent.QuestionAuthorId, NotificationType.QaAnswer,
            $"New answer in {domainEvent.CourseTitle}", "Your question has received an answer.",
            $"/Student/Qa?courseId={domainEvent.CourseId}");
        await _uow.SaveChangesAsync(ct);
    }

    public async Task OnEventAsync(AnnouncementPublished domainEvent, CancellationToken ct)
    {
        var studentIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.CourseId == domainEvent.CourseId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.StudentId)
            .ToListAsync(ct);

        foreach (var studentId in studentIds)
        {
            Add(studentId, NotificationType.Announcement,
                $"Announcement in {domainEvent.CourseTitle}", domainEvent.AnnouncementTitle,
                $"/Student/Announcements?courseId={domainEvent.CourseId}");
        }
        await _uow.SaveChangesAsync(ct);
    }

    private void Add(int userId, NotificationType type, string title, string body, string link) =>
        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Type = type,
            Title = Clip(title, MaxTitle),
            Body = Clip(body, MaxBody),
            LinkUrl = Clip(link, MaxLink),
            CreatedAtUtc = _clock.UtcNow,
        });

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..max];
}
