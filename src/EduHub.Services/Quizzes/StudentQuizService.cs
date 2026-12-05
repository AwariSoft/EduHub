using System.ComponentModel.DataAnnotations;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Events;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Quizzes;

public record QuizPassed(int StudentId, int CourseId, DateTime OccurredAtUtc) : IDomainEvent;
public record CourseCompleted(int StudentId, int CourseId, DateTime OccurredAtUtc) : IDomainEvent;
public record QuizLink(int Id, int? SectionId, string Title, int Threshold, bool Required, bool Passed, bool Unlocked);
public record StudentQuestion(int Id, string Text, bool FreeText, List<string> Choices,
    string? Response, string? Answer, string? Explanation, bool? Correct);
public record AttemptPage(int Id, int CourseId, int QuizId, string Title, int Threshold, int Score, bool Passed,
    bool Submitted, List<StudentQuestion> Questions, List<AttemptSummary> History);
public record AttemptSummary(int Id, int Score, bool Passed);

public sealed class StudentQuizService(ApplicationDbContext db, IClock clock, IEventPublisher events, IEnumerable<IQuestionGrader> graders)
{
    private IQueryable<Enrollment> Accessible(int studentId, int courseId) => db.Enrollments.Where(e =>
        e.StudentId == studentId && e.CourseId == courseId && !e.Course.IsDeleted &&
        (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed));

    public async Task<List<QuizLink>> LinksAsync(int studentId, int courseId, CancellationToken ct)
    {
        var enrollment = await Accessible(studentId, courseId).Select(e => (int?)e.EnrollmentId).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException();
        var passed = db.Set<QuizAttempt>().Where(a => a.EnrollmentId == enrollment && a.SubmittedAtUtc != null && a.Passed);
        var quizzes = db.Set<Quiz>().Where(q => q.CourseId == courseId);
        return await quizzes.Where(q => q.Questions.Any()).OrderBy(q => q.Id).Select(q => new QuizLink(
            q.Id, q.SectionId, q.Title, q.PassingScorePercent, q.IsRequired, passed.Any(a => a.QuizId == q.Id),
            !db.Lessons.Any(l => l.Section.CourseId == courseId && (q.SectionId == null || q.SectionId == l.SectionId)
                && !db.LessonProgresses.Any(p => p.EnrollmentId == enrollment && p.LessonId == l.LessonId)) &&
            (q.SectionId != null || !quizzes.Any(s => s.SectionId != null && s.IsRequired && !passed.Any(a => a.QuizId == s.Id)))
        )).ToListAsync(ct);
    }

    private async Task<int> LockEnrollmentAsync(int studentId, int courseId, CancellationToken ct)
    {
        return await db.Enrollments.FromSqlInterpolated($"SELECT * FROM dbo.Enrollment WITH (UPDLOCK,HOLDLOCK) WHERE StudentId={studentId} AND CourseId={courseId}")
            .Where(e => !e.Course.IsDeleted && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed))
            .Select(e => (int?)e.EnrollmentId).SingleOrDefaultAsync(ct) ?? throw new NotFoundException();
    }

    public async Task<int> StartAsync(int studentId, int courseId, int quizId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var enrollment = await LockEnrollmentAsync(studentId, courseId, ct);
        var link = (await LinksAsync(studentId, courseId, ct)).SingleOrDefault(q => q.Id == quizId) ?? throw new NotFoundException();
        if (!link.Unlocked) throw new ValidationException("Complete the required lessons and section quizzes first.");
        var row = await db.Set<QuizAttempt>().SingleOrDefaultAsync(a => a.EnrollmentId == enrollment && a.QuizId == quizId && a.SubmittedAtUtc == null, ct);
        if (row == null)
        {
            row = db.Add(new QuizAttempt { EnrollmentId = enrollment, QuizId = quizId, StartedAtUtc = clock.UtcNow }).Entity;
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return row.Id;
    }

    private async Task<QuizAttempt> AttemptAsync(int studentId, int courseId, int id, CancellationToken ct)
    {
        var accessible = Accessible(studentId, courseId);
        return await db.Set<QuizAttempt>().Include(a => a.Answers).SingleOrDefaultAsync(a => a.Id == id &&
            accessible.Any(e => e.EnrollmentId == a.EnrollmentId), ct) ?? throw new NotFoundException();
    }

    private Task<Quiz> QuizAsync(int courseId, int quizId, CancellationToken ct) => db.Set<Quiz>().AsNoTracking()
        .Include(q => q.Questions.OrderBy(x => x.Id)).ThenInclude(q => q.Options.OrderBy(o => o.Id))
        .SingleAsync(q => q.Id == quizId && q.CourseId == courseId, ct);

    public async Task<AttemptPage> ReadAsync(int studentId, int courseId, int id, CancellationToken ct)
    {
        var attempt = await AttemptAsync(studentId, courseId, id, ct);
        var quiz = await QuizAsync(courseId, attempt.QuizId, ct);
        var submitted = attempt.SubmittedAtUtc.HasValue;
        var answers = attempt.Answers.ToDictionary(a => a.QuizQuestionId);
        var questions = quiz.Questions.Select(q =>
        {
            answers.TryGetValue(q.Id, out var answer);
            return new StudentQuestion(q.Id, q.Text, q.Type == QuestionType.FillInBlank,
                q.Type == QuestionType.FillInBlank ? [] : q.Options.Select(o => o.Text).ToList(),
                answer?.Response, submitted ? string.Join(" / ", q.Options.Where(o => o.IsCorrect).Select(o => o.Text)) : null,
                submitted ? q.Explanation : null, answer?.Correct);
        }).ToList();
        var history = await db.Set<QuizAttempt>().Where(a => a.EnrollmentId == attempt.EnrollmentId && a.QuizId == quiz.Id && a.SubmittedAtUtc != null)
            .OrderByDescending(a => a.Id).Select(a => new AttemptSummary(a.Id, a.ScorePercent, a.Passed)).ToListAsync(ct);
        return new(id, courseId, quiz.Id, quiz.Title, quiz.PassingScorePercent, attempt.ScorePercent, attempt.Passed, submitted, questions, history);
    }

    public async Task SubmitAsync(int studentId, int courseId, int id, Dictionary<int,string> responses, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockEnrollmentAsync(studentId, courseId, ct);
        var attempt = await AttemptAsync(studentId, courseId, id, ct);
        if (attempt.SubmittedAtUtc.HasValue) return;
        var quiz = await QuizAsync(courseId, attempt.QuizId, ct);
        var earned = 0;
        foreach (var q in quiz.Questions)
        {
            if (!responses.TryGetValue(q.Id, out var response) || string.IsNullOrWhiteSpace(response) || response.Length > 500 ||
                (q.Type != QuestionType.FillInBlank && !q.Options.Any(o => o.Text == response)))
                throw new ValidationException("Answer every question using an available choice or a short written answer.");
            var correct = graders.Single(g => g.Supports(q.Type)).Grade(q, response);
            if (correct) earned += q.Points;
            attempt.Answers.Add(new QuizAttemptAnswer { QuizQuestionId = q.Id, Response = response.Trim(), Correct = correct });
        }
        attempt.ScorePercent = (int)(100L * earned / quiz.Questions.Sum(q => q.Points));
        attempt.Passed = attempt.ScorePercent >= quiz.PassingScorePercent;
        attempt.SubmittedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        if (attempt.Passed) await events.PublishAsync(new QuizPassed(studentId, courseId, clock.UtcNow), ct);
    }
}
