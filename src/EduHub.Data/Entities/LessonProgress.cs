namespace EduHub.Data.Entities;

/// <summary>A lesson a student has marked complete within one enrolment. At most one row per enrolment and lesson.</summary>
public class LessonProgress
{
    public int LessonProgressId { get; set; }
    public int EnrollmentId { get; set; }
    public Enrollment Enrollment { get; set; } = null!;
    public int LessonId { get; set; }
    public Lesson Lesson { get; set; } = null!;
    public DateTime CompletedAtUtc { get; set; }
}
