namespace EduHub.Data.Entities;

public enum InstructorReviewDecision { Approve = 0, Reject = 1, RequestChanges = 2 }

public sealed record InstructorEvaluation(int Experience, int Qualifications, int Portfolio, int Teaching, int Completeness)
{
    public int Total => Experience + Qualifications + Portfolio + Teaching + Completeness;
    public bool IsValid => Experience is >= 0 and <= 20 && Qualifications is >= 0 and <= 15 &&
        Portfolio is >= 0 and <= 25 && Teaching is >= 0 and <= 30 && Completeness is >= 0 and <= 10;
    public bool MeetsApprovalThreshold => IsValid && Total >= 75 && Teaching >= 20;
}

/// <summary>Immutable decision for one submitted revision. Role changes are outside this entity.</summary>
public sealed class InstructorReview
{
    private InstructorReview() { }
    public int Id { get; private set; }
    public int ApplicationId { get; private set; }
    public int ReviewerUserId { get; private set; }
    public InstructorReviewDecision Decision { get; private set; }
    public int ExperienceScore { get; private set; }
    public int QualificationsScore { get; private set; }
    public int PortfolioScore { get; private set; }
    public int TeachingScore { get; private set; }
    public int CompletenessScore { get; private set; }
    public bool EvidenceVerified { get; private set; }
    public string Reason { get; private set; } = "";
    public DateTime ReviewedAtUtc { get; private set; }

    internal static InstructorReview Create(int applicationId, int reviewerId, InstructorReviewDecision decision,
        InstructorEvaluation scores, bool evidenceVerified, string reason, DateTime now)
    {
        InstructorApplication.RequireUtc(now);
        if (applicationId <= 0 || reviewerId <= 0 || !Enum.IsDefined(decision) || !scores.IsValid)
            throw new ArgumentException("Invalid instructor review.");
        var note = InstructorApplication.Bounded(reason, 2000);
        if (note.Length == 0) throw new ArgumentException("A decision reason is required.");
        if (decision == InstructorReviewDecision.Approve && (!scores.MeetsApprovalThreshold || !evidenceVerified))
            throw new InvalidOperationException("Approval requires verified evidence and passing evaluation scores.");
        return new InstructorReview { ApplicationId = applicationId, ReviewerUserId = reviewerId, Decision = decision,
            ExperienceScore = scores.Experience, QualificationsScore = scores.Qualifications, PortfolioScore = scores.Portfolio,
            TeachingScore = scores.Teaching, CompletenessScore = scores.Completeness, EvidenceVerified = evidenceVerified,
            Reason = note, ReviewedAtUtc = now };
    }
}
