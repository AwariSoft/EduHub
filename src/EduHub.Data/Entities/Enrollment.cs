namespace EduHub.Data.Entities;

public enum EnrollmentStatus : byte
{
    Active = 0,
    Completed = 1,
    Cancelled = 2,
    /// <summary>Access removed after a full refund of the order that granted it (BR-21). Grants no access.</summary>
    Revoked = 3
}

/// <summary>A student's access to a course. At most one per student and course.</summary>
public class Enrollment
{
    public int EnrollmentId { get; set; }
    public int StudentId { get; set; }
    public StudentProfile Student { get; set; } = null!;
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
    public EnrollmentStatus Status { get; set; }
    public decimal PricePaid { get; set; }
    /// <summary>The paid order that granted access. Null for free enrollments.</summary>
    public int? OrderId { get; set; }
    public Order? Order { get; set; }
    public DateTime EnrolledAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? RevokedReason { get; set; }
}
