namespace EduHub.Data.Entities;

public class CourseTag
{
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public int TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}
