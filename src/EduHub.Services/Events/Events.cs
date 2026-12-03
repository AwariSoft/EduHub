namespace EduHub.Services.Events;

/// <summary>Something that happened in the domain. Published only after the originating change has committed.</summary>
public interface IDomainEvent
{
    DateTime OccurredAtUtc { get; }
}

/// <summary>Observer (ADR-0006). Scoped; one implementation per event type it handles.</summary>
public interface IEventObserver<in TEvent> where TEvent : IDomainEvent
{
    Task OnEventAsync(TEvent domainEvent, CancellationToken ct);
}

public interface IEventPublisher
{
    Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default) where TEvent : IDomainEvent;
}

public sealed record EnrollmentCreated(int EnrollmentId, int StudentId, int CourseId, string CourseTitle, DateTime OccurredAtUtc) : IDomainEvent;

public sealed record QaQuestionPosted(int QuestionId, int CourseId, int StudentId, DateTime OccurredAtUtc) : IDomainEvent;

public sealed record QaAnswerPosted(int QuestionId, int AnswerId, int CourseId, int QuestionAuthorId, string CourseTitle, DateTime OccurredAtUtc) : IDomainEvent;

public sealed record AnnouncementPublished(int AnnouncementId, int CourseId, string CourseTitle, string AnnouncementTitle, DateTime OccurredAtUtc) : IDomainEvent;
