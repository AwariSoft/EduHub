namespace EduHub.Data.Entities;

/// <summary>FR-AUTH-05. Shares its key with the owning user (1:0..1).</summary>
public class StudentProfile
{
    public int StudentId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public string? Preferences { get; set; }
}
