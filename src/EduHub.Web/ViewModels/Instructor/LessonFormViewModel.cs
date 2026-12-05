using System.ComponentModel.DataAnnotations;
using EduHub.Services.Curriculum;

namespace EduHub.Web.ViewModels.Instructor;

/// <summary>Lesson form posted for both add and edit. Duration is split into minutes and seconds for the UI.</summary>
public sealed class LessonFormViewModel
{
    public int SectionId { get; set; }

    public string? Title { get; set; }

    public string? Description { get; set; }

    [Range(0, 720, ErrorMessage = "Minutes must be between 0 and 720.")]
    public int DurationMinutes { get; set; }

    [Range(0, 59, ErrorMessage = "Seconds must be between 0 and 59.")]
    public int DurationSeconds { get; set; }

    public bool IsFreePreview { get; set; }

    public string? VideoUrl { get; set; }

    public LessonRequest ToRequest() => new(
        Title ?? string.Empty,
        Description,
        DurationMinutes * 60 + DurationSeconds,
        IsFreePreview,
        VideoUrl);

    public static LessonFormViewModel FromLesson(LessonViewModel lesson) => new()
    {
        Title = lesson.Title,
        Description = lesson.Description,
        DurationMinutes = lesson.DurationSeconds / 60,
        DurationSeconds = lesson.DurationSeconds % 60,
        IsFreePreview = lesson.IsFreePreview,
        VideoUrl = lesson.VideoUrl,
    };
}
