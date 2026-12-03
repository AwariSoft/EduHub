namespace EduHub.Data.Entities;

public sealed class CourseReview
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int StudentId { get; set; }
    public StudentProfile Student { get; set; } = null!;
    public int Stars { get; set; }
    public string Body { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; }
    public List<ReviewVote> Votes { get; set; } = [];
}

public sealed class ReviewVote
{
    public int ReviewId { get; set; }
    public int UserId { get; set; }
}
