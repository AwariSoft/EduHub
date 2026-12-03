namespace EduHub.Data.Entities;

/// <summary>A student's question about a course. Visible to enrolled students, the course instructor and admins.</summary>
public class QaQuestion
{
    public int QaQuestionId { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int StudentId { get; set; }
    public StudentProfile Student { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public ICollection<QaAnswer> Answers { get; set; } = new List<QaAnswer>();
}

/// <summary>
/// An answer by the course instructor or an admin. Author is an identity user because admins also answer (BR-27),
/// which the physical model's StudentId FK does not allow.
/// </summary>
public class QaAnswer
{
    public int QaAnswerId { get; set; }
    public int QaQuestionId { get; set; }
    public QaQuestion Question { get; set; } = null!;
    public int AuthorUserId { get; set; }
    public ApplicationUser AuthorUser { get; set; } = null!;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}

public class Announcement
{
    public int AnnouncementId { get; set; }
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
