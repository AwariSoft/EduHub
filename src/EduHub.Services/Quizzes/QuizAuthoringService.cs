using System.ComponentModel.DataAnnotations;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Courses;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Quizzes;

public sealed record QuizEditor(int CourseId, int? SectionId, string CourseTitle, Quiz? Quiz, bool Editable);

public sealed class QuizAuthoringService(ApplicationDbContext db, ICourseService courses)
{
    public async Task<QuizEditor> ReadAsync(int owner, int courseId, int? sectionId, CancellationToken ct)
    {
        var course = await courses.GetOwnedAsync(owner, courseId, ct);
        if (sectionId.HasValue && !await db.Sections.AnyAsync(s => s.SectionId == sectionId && s.CourseId == courseId, ct))
            throw new NotFoundException();
        var quiz = await db.Set<Quiz>().AsNoTracking().Include(q => q.Questions.OrderBy(x => x.Id))
            .ThenInclude(q => q.Options.OrderBy(o => o.Id))
            .SingleOrDefaultAsync(q => q.CourseId == courseId && q.SectionId == sectionId, ct);
        return new(courseId, sectionId, course.Title, quiz, course.CanEditContent &&
            (quiz == null || !await db.Set<QuizAttempt>().AnyAsync(a => a.QuizId == quiz.Id, ct)));
    }

    private async Task<QuizEditor> LockAsync(int owner, int courseId, int? sectionId, CancellationToken ct)
    {
        // Share the course row lock with publication and serialize concurrent authoring actions.
        var owned = await db.Courses.FromSqlInterpolated($"SELECT * FROM dbo.Course WITH (UPDLOCK,HOLDLOCK) WHERE CourseId={courseId} AND InstructorProfileId={owner}").AnyAsync(ct);
        if (!owned) throw new NotFoundException();
        var editor = await ReadAsync(owner, courseId, sectionId, ct);
        if (!editor.Editable) throw new ValidationException("Only unattempted quizzes in editable courses without enrollment or order history can be changed.");
        return editor;
    }

    public async Task SaveAsync(int owner, int courseId, int? sectionId, string title, int threshold, bool required, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 160 || threshold is < 1 or > 100)
            throw new ValidationException("Enter a title and a passing score from 1 to 100.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var editor = await LockAsync(owner, courseId, sectionId, ct);
        var quiz = editor.Quiz == null ? db.Add(new Quiz { CourseId = courseId, SectionId = sectionId }).Entity :
            await db.Set<Quiz>().SingleAsync(q => q.Id == editor.Quiz.Id, ct);
        quiz.Title = title.Trim();
        quiz.PassingScorePercent = threshold;
        quiz.IsRequired = required;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task QuestionAsync(int owner, int courseId, int? sectionId, string kind, string prompt, string explanation,
        int points, string? choices, int correctChoice, int? removeId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var editor = await LockAsync(owner, courseId, sectionId, ct);
        var quiz = editor.Quiz ?? throw new NotFoundException();
        if (removeId.HasValue)
        {
            var row = await db.Set<QuizQuestion>().SingleOrDefaultAsync(q => q.Id == removeId && q.QuizId == quiz.Id, ct)
                ?? throw new NotFoundException();
            db.Remove(row);
        }
        else
        {
            if (!Enum.TryParse<QuestionType>(kind, out var type) || !Enum.IsDefined(type) || points is < 1 or > 100 ||
                string.IsNullOrWhiteSpace(prompt) || prompt.Length > 2000 || string.IsNullOrWhiteSpace(explanation) || explanation.Length > 2000)
                throw new ValidationException("Provide a valid question, explanation and 1–100 points.");
            var options = type == QuestionType.TrueFalse ? new[] { "True", "False" } :
                (choices ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (options.Length > 20 || options.Any(o => o.Length > 500) || options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Length ||
                (type == QuestionType.FillInBlank ? options.Length == 0 : options.Length < 2 || correctChoice < 1 || correctChoice > options.Length))
                throw new ValidationException("Provide distinct answer options and a valid correct option number.");
            db.Add(new QuizQuestion { QuizId = quiz.Id, Type = type, Text = prompt.Trim(), Explanation = explanation.Trim(),
                Points = points, Options = options.Select((text, i) => new QuizOption { Text = text,
                    IsCorrect = type == QuestionType.FillInBlank || correctChoice == i + 1 }).ToList() });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
