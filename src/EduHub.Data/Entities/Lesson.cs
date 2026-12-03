namespace EduHub.Data.Entities;

public class Lesson
{
    public int LessonId { get; set; }
    public int SectionId { get; set; }
    public Section Section { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int OrderIndex { get; set; }
    public int DurationSeconds { get; set; }
    public bool IsFreePreview { get; set; }
    public string? VideoUrl { get; set; }
}
