using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Services.Common;
using EduHub.Services.Enrollments;
using EduHub.Services.Events;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Qa;

public sealed record QaAnswerDto(int AnswerId, string Body, string AuthorName, DateTime CreatedAtUtc);

public sealed record QaQuestionDto(int QuestionId, string Title, string Body, string AuthorName, DateTime CreatedAtUtc,
    IReadOnlyList<QaAnswerDto> Answers);

public interface IQaService
{
    /// <summary>Paged questions for a course. Students must be enrolled; the owning instructor and admins may read.</summary>
    Task<PagedResult<QaQuestionDto>> ListAsync(ICurrentUser caller, int courseId, int page, int pageSize, CancellationToken ct = default);

    Task<int> PostQuestionAsync(ICurrentUser caller, int courseId, string title, string body, CancellationToken ct = default);

    /// <summary>Owning instructor or admin only. Other callers receive NotFound.</summary>
    Task<int> PostAnswerAsync(ICurrentUser caller, int questionId, string body, CancellationToken ct = default);
}

public class QaService : IQaService
{
    private const int MaxQuestionTitle = 256;
    private const int MaxBody = 5000;

    private readonly ApplicationDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IEnrollmentService _enrollments;
    private readonly IClock _clock;
    private readonly IEventPublisher _events;

    public QaService(ApplicationDbContext db, IUnitOfWork uow, IEnrollmentService enrollments, IClock clock, IEventPublisher events)
    {
        _db = db;
        _uow = uow;
        _enrollments = enrollments;
        _clock = clock;
        _events = events;
    }

    public async Task<PagedResult<QaQuestionDto>> ListAsync(ICurrentUser caller, int courseId, int page, int pageSize, CancellationToken ct = default)
    {
        await RequireReadableCourseAsync(caller, courseId, ct);
        (page, pageSize) = Paging.Normalize(page, pageSize);

        var query = _db.QaQuestions.AsNoTracking().Where(q => q.CourseId == courseId);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(q => q.CreatedAtUtc).ThenByDescending(q => q.QaQuestionId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(q => new QaQuestionDto(q.QaQuestionId, q.Title, q.Body, q.Student.User.DisplayName, q.CreatedAtUtc,
                q.Answers.OrderBy(a => a.CreatedAtUtc).ThenBy(a => a.QaAnswerId)
                    .Select(a => new QaAnswerDto(a.QaAnswerId, a.Body, a.AuthorUser.DisplayName, a.CreatedAtUtc))
                    .ToList()))
            .ToListAsync(ct);

        return new PagedResult<QaQuestionDto>(items, page, pageSize, total);
    }

    public async Task<int> PostQuestionAsync(ICurrentUser caller, int courseId, string title, string body, CancellationToken ct = default)
    {
        if (caller.Role != Roles.Student || caller.UserId is not int studentId)
            throw new ForbiddenException("Only students can ask questions.");

        var questionTitle = TextRules.Require(title, MaxQuestionTitle, "Question title");
        var questionBody = TextRules.Require(body, MaxBody, "Question");
        await RequireReadableCourseAsync(caller, courseId, ct);

        var question = new QaQuestion
        {
            CourseId = courseId,
            StudentId = studentId,
            Title = questionTitle,
            Body = questionBody,
            CreatedAtUtc = _clock.UtcNow,
        };
        _db.QaQuestions.Add(question);
        await _uow.SaveChangesAsync(ct);

        await _events.PublishAsync(new QaQuestionPosted(question.QaQuestionId, courseId, studentId, _clock.UtcNow), ct);
        return question.QaQuestionId;
    }

    public async Task<int> PostAnswerAsync(ICurrentUser caller, int questionId, string body, CancellationToken ct = default)
    {
        var question = await _db.QaQuestions.AsNoTracking()
            .Where(q => q.QaQuestionId == questionId)
            .Select(q => new { q.CourseId, q.StudentId, q.Course.Title, q.Course.InstructorProfileId })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException();

        if (caller.Role != Roles.Admin)
            OwnershipGuard.EnsureOwner(question.InstructorProfileId, caller);
        if (caller.UserId is not int authorId)
            throw new ForbiddenException();

        var answer = new QaAnswer
        {
            QaQuestionId = questionId,
            AuthorUserId = authorId,
            Body = TextRules.Require(body, MaxBody, "Answer"),
            CreatedAtUtc = _clock.UtcNow,
        };
        _db.QaAnswers.Add(answer);
        await _uow.SaveChangesAsync(ct);

        await _events.PublishAsync(new QaAnswerPosted(questionId, answer.QaAnswerId, question.CourseId,
            question.StudentId, question.Title, _clock.UtcNow), ct);
        return answer.QaAnswerId;
    }

    /// <summary>
    /// Admins and the owning instructor may read any course. Students must be enrolled in a published course.
    /// Everything else gets NotFound (IDOR-safe) or Forbidden for an unenrolled student.
    /// </summary>
    private async Task RequireReadableCourseAsync(ICurrentUser caller, int courseId, CancellationToken ct)
    {
        var course = await _db.Courses.AsNoTracking()
            .Where(c => c.CourseId == courseId)
            .Select(c => new { c.Status, c.InstructorProfileId })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException();

        if (caller.Role == Roles.Admin)
            return;
        if (caller.Role == Roles.Instructor)
        {
            OwnershipGuard.EnsureOwner(course.InstructorProfileId, caller);
            return;
        }
        if (caller.Role == Roles.Student && caller.UserId is int studentId)
        {
            if (course.Status != CourseStatus.Published)
                throw new NotFoundException();
            if (!await _enrollments.IsEnrolledAsync(studentId, courseId, ct))
                throw new ForbiddenException("Enrol in this course to view its questions.");
            return;
        }
        throw new ForbiddenException();
    }
}
