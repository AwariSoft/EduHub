using EduHub.Data.Entities;
using EduHub.Services.Curriculum;
using EduHub.Services.Courses;

namespace EduHub.Web.ViewModels.Instructor;

public sealed class CurriculumBuilderViewModel
{
    public int CourseId { get; init; }
    public string CourseTitle { get; init; } = string.Empty;
    public CourseStatus Status { get; init; }
    public IReadOnlyList<SectionViewModel> Sections { get; init; } = [];

    public bool HasLearnerHistory { get; init; }
    public bool IsEditable => CourseEditingPolicy.CanEditContent(Status, HasLearnerHistory);
    public int LessonCount => Sections.Sum(s => s.Lessons.Count);
    public int TotalDurationSeconds => Sections.Sum(s => s.Lessons.Sum(l => l.DurationSeconds));
    public string TotalDurationLabel => FormatDuration(TotalDurationSeconds);

    /// <summary>Readiness hints. These are advisory only; submission rules are enforced when submission is built (W2-12).</summary>
    public IReadOnlyList<string> Hints
    {
        get
        {
            var hints = new List<string>();
            if (Sections.Count == 0)
            {
                hints.Add("Add a section to start your curriculum.");
                return hints;
            }

            if (LessonCount == 0)
            {
                hints.Add("Add at least one lesson so students have content to learn.");
            }

            foreach (var section in Sections.Where(s => s.Lessons.Count == 0))
            {
                hints.Add($"“{section.Title}” has no lessons yet.");
            }

            return hints;
        }
    }

    public static CurriculumBuilderViewModel From(CurriculumDto dto) => new()
    {
        CourseId = dto.CourseId,
        CourseTitle = dto.CourseTitle,
        Status = dto.Status,
        HasLearnerHistory = dto.HasLearnerHistory,
        Sections = dto.Sections.Select(s => new SectionViewModel(
            s.SectionId,
            s.Title,
            s.Lessons.Select(l => new LessonViewModel(l.LessonId, l.Title, l.Description, l.DurationSeconds,
                l.IsFreePreview, l.VideoUrl)).ToList())).ToList(),
    };

    public static string FormatDuration(int seconds)
    {
        var span = TimeSpan.FromSeconds(seconds);
        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}"
            : $"{span.Minutes}:{span.Seconds:00}";
    }
}

public sealed record SectionViewModel(int SectionId, string Title, IReadOnlyList<LessonViewModel> Lessons);

public sealed record LessonViewModel(int LessonId, string Title, string? Description, int DurationSeconds,
    bool IsFreePreview, string? VideoUrl)
{
    public string DurationLabel => CurriculumBuilderViewModel.FormatDuration(DurationSeconds);
}
