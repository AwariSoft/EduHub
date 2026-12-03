namespace EduHub.Data.Entities;

public sealed class StudentLessonState
{
    public int EnrollmentId { get; set; }
    public int LessonId { get; set; }
    public int PositionSeconds { get; set; }
    public int WatchedThroughSeconds { get; set; }
    public bool Bookmarked { get; set; }
    public DateTime? LastPlaybackUtc { get; set; }
}

public sealed class StudentLessonNote
{
    public int Id { get; set; }
    public int EnrollmentId { get; set; }
    public int LessonId { get; set; }
    public int PositionSeconds { get; set; }
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}
