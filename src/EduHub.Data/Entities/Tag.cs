namespace EduHub.Data.Entities;

public class Tag
{
    public int TagId { get; set; }
    public string Name { get; set; } = string.Empty;
    public ICollection<CourseTag> CourseTags { get; set; } = new List<CourseTag>();
}
