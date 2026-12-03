namespace EduHub.Data.Entities;
public sealed class LearningPath
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Track { get; set; } = "";
    public string TargetRole { get; set; } = "";
    public string Skills { get; set; } = "";
    public CourseLevel Level { get; set; }
    public bool IsPublished { get; set; }
    public ICollection<LearningPathCourse> Courses { get; set; } = new List<LearningPathCourse>();
}
public sealed class LearningPathCourse
{
    public int LearningPathId { get; set; }
    public LearningPath LearningPath { get; set; } = null!;
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int SortOrder { get; set; }
}
public sealed class StudentLearningPath
{
    public int StudentId { get; set; }
    public StudentProfile Student { get; set; } = null!;
    public int LearningPathId { get; set; }
    public LearningPath LearningPath { get; set; } = null!;
    public DateTime? JoinedAtUtc { get; set; }
    public bool IsSaved { get; set; }
}
