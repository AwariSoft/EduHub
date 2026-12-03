namespace EduHub.Data.Entities;

public sealed class CourseCertificate
{
    public int EnrollmentId { get; set; }
    public Enrollment Enrollment { get; set; } = null!;
    public string Code { get; set; } = "";
    public string Recipient { get; set; } = "";
    public string CourseTitle { get; set; } = "";
    public string Instructor { get; set; } = "";
    public DateTime CompletedAtUtc { get; set; }
    public DateTime IssuedAtUtc { get; set; }
}
