namespace EduHub.Data.Entities;

public class Course
{
    public int CourseId { get; set; }
    public int InstructorProfileId { get; set; }
    public InstructorProfile InstructorProfile { get; set; } = null!;
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public string Code { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ShortDescription { get; set; }
    public string? Language { get; set; }
    public bool DescriptionIsFormatted { get; set; }
    public decimal Price { get; set; }
    public CourseLevel Level { get; set; }
    public CourseStatus Status { get; set; }
    public string? ThumbnailPath { get; set; }

    // Denormalised from Review (ADR-0012); updated in the same transaction as review changes.
    public decimal AverageRating { get; set; }
    public int ReviewCount { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ICollection<Section> Sections { get; set; } = new List<Section>();
    public ICollection<CourseTag> CourseTags { get; set; } = new List<CourseTag>();
}
