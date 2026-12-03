namespace EduHub.Data.Entities;

/// <summary>FR-AUTH-06/07. Shares its key with the owning user (1:0..1). Earnings arrive in W3-15 (PD-07).</summary>
public class InstructorProfile
{
    public int InstructorProfileId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public string? Bio { get; set; }
    public string? ProfessionalTitle { get; set; }
    public string? Expertise { get; set; }
    public string? WebsiteUrl { get; set; }
    public string? LinkedInUrl { get; set; }
    public string? GitHubUrl { get; set; }
    public bool EnrollmentEmails { get; set; } = true;
    public bool ApprovalEmails { get; set; } = true;
    public bool PlatformEmails { get; set; }
    public InstructorApprovalStatus ApprovalStatus { get; set; } = InstructorApprovalStatus.Pending;
    public DateTime AppliedAtUtc { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
}
