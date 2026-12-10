namespace EduHub.Data.Entities;

// Separate from InstructorApprovalStatus: the existing profile and single-role contract are unchanged.
public enum InstructorApplicationStatus
{
    Draft = 0, Submitted = 1, UnderReview = 2, ChangesRequired = 3,
    Approved = 4, Rejected = 5, Superseded = 6
}

public sealed record InstructorQualifications(
    string ProfessionalTitle, string Bio, string Expertise, int YearsOfExperience,
    string Education, string ProfessionalExperience, string TeachingExperience,
    string TeachingLanguages, string EvidenceUrl, string TeachingDemoUrl);

/// <summary>One application revision. Submitted qualifications must never be edited in place.</summary>
public sealed class InstructorApplication
{
    private InstructorApplication() { }

    public int Id { get; private set; }
    public int ApplicantUserId { get; private set; }
    public int Revision { get; private set; }
    public InstructorApplicationStatus Status { get; private set; }
    public string ProfessionalTitle { get; private set; } = "";
    public string Bio { get; private set; } = "";
    public string Expertise { get; private set; } = "";
    public int YearsOfExperience { get; private set; }
    public string Education { get; private set; } = "";
    public string ProfessionalExperience { get; private set; } = "";
    public string TeachingExperience { get; private set; } = "";
    public string TeachingLanguages { get; private set; } = "";
    public string EvidenceUrl { get; private set; } = "";
    public string TeachingDemoUrl { get; private set; } = "";
    public string? TermsVersion { get; private set; }
    public DateTime? TermsAcceptedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public DateTime? SubmittedAtUtc { get; private set; }
    public DateTime? ReviewStartedAtUtc { get; private set; }
    public DateTime? DecidedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static InstructorApplication CreateDraft(int applicantUserId, int revision, DateTime now)
    {
        if (applicantUserId <= 0 || revision <= 0) throw new ArgumentOutOfRangeException(nameof(revision));
        RequireUtc(now);
        return new InstructorApplication { ApplicantUserId = applicantUserId, Revision = revision,
            Status = InstructorApplicationStatus.Draft, CreatedAtUtc = now, UpdatedAtUtc = now };
    }

    public void UpdateQualifications(InstructorQualifications value, DateTime now)
    {
        RequireStatus(InstructorApplicationStatus.Draft);
        RequireTime(now);
        // Drafts may be incomplete; enforce maximum lengths immediately, minima on submission.
        var title = Bounded(value.ProfessionalTitle, 160);
        var bio = Bounded(value.Bio, 2000);
        var expertise = Bounded(value.Expertise, 500);
        var education = Bounded(value.Education, 2000);
        var experience = Bounded(value.ProfessionalExperience, 2000);
        var teaching = Bounded(value.TeachingExperience, 2000);
        var languages = Bounded(value.TeachingLanguages, 256);
        var evidence = Bounded(value.EvidenceUrl, 512);
        var demo = Bounded(value.TeachingDemoUrl, 512);
        if (value.YearsOfExperience is < 0 or > 80) throw new ArgumentException("Invalid years of experience.");
        if ((evidence.Length > 0 && !IsHttpsUrl(evidence)) || (demo.Length > 0 && !IsHttpsUrl(demo)))
            throw new ArgumentException("Evidence and demonstration links must be HTTPS URLs without credentials.");
        ProfessionalTitle = title; Bio = bio; Expertise = expertise; Education = education;
        ProfessionalExperience = experience; TeachingExperience = teaching; TeachingLanguages = languages;
        EvidenceUrl = evidence; TeachingDemoUrl = demo; YearsOfExperience = value.YearsOfExperience;
        UpdatedAtUtc = now;
    }

    public void AcceptTerms(string version, DateTime now)
    {
        RequireStatus(InstructorApplicationStatus.Draft);
        RequireTime(now);
        var accepted = Bounded(version, 80);
        if (accepted.Length == 0) throw new ArgumentException("A terms version is required.");
        TermsVersion = accepted; TermsAcceptedAtUtc = now; UpdatedAtUtc = now;
    }

    public void Submit(IReadOnlyCollection<InstructorDocument> documents, DateTime now)
    {
        RequireStatus(InstructorApplicationStatus.Draft);
        RequireTime(now);
        EnsureComplete(documents);
        Status = InstructorApplicationStatus.Submitted; SubmittedAtUtc = now; UpdatedAtUtc = now;
    }

    public void BeginReview(DateTime now)
    {
        RequireStatus(InstructorApplicationStatus.Submitted);
        RequireTime(now);
        Status = InstructorApplicationStatus.UnderReview; ReviewStartedAtUtc = now; UpdatedAtUtc = now;
    }

    /// <summary>Caller must persist the returned review and profile/role effects atomically with this change.</summary>
    public InstructorReview Decide(int reviewerUserId, InstructorReviewDecision decision, InstructorEvaluation scores,
        bool evidenceVerified, string reason, IReadOnlyCollection<InstructorDocument> documents, DateTime now)
    {
        RequireStatus(InstructorApplicationStatus.UnderReview);
        RequireTime(now);
        if (reviewerUserId <= 0 || reviewerUserId == ApplicantUserId) throw new ArgumentException("Invalid reviewer.");
        var review = InstructorReview.Create(Id, reviewerUserId, decision, scores, evidenceVerified, reason, now);
        if (decision == InstructorReviewDecision.Approve) EnsureComplete(documents);
        Status = decision switch
        {
            InstructorReviewDecision.Approve => InstructorApplicationStatus.Approved,
            InstructorReviewDecision.Reject => InstructorApplicationStatus.Rejected,
            InstructorReviewDecision.RequestChanges => InstructorApplicationStatus.ChangesRequired,
            _ => throw new ArgumentOutOfRangeException(nameof(decision))
        };
        DecidedAtUtc = now; UpdatedAtUtc = now;
        return review;
    }

    /// <summary>Persist the old status first and the new draft in one transaction (filtered unique index).</summary>
    public InstructorApplication CreateNextRevision(DateTime now)
    {
        RequireTime(now);
        if (Status is not (InstructorApplicationStatus.ChangesRequired or InstructorApplicationStatus.Rejected))
            throw new InvalidOperationException("Only a returned or rejected application can be revised.");
        var next = CreateDraft(ApplicantUserId, checked(Revision + 1), now);
        next.UpdateQualifications(new InstructorQualifications(ProfessionalTitle, Bio, Expertise, YearsOfExperience,
            Education, ProfessionalExperience, TeachingExperience, TeachingLanguages, EvidenceUrl, TeachingDemoUrl), now);
        // New revision requires fresh terms acceptance and evidence; old documents are never moved.
        if (Status == InstructorApplicationStatus.ChangesRequired)
        {
            Status = InstructorApplicationStatus.Superseded; UpdatedAtUtc = now;
        }
        return next;
    }

    public void EnsureDraft() => RequireStatus(InstructorApplicationStatus.Draft);

    // Evidence writes must participate in the same application concurrency boundary as submission.
    public void TouchDraft(DateTime now)
    {
        EnsureDraft();
        RequireTime(now);
        UpdatedAtUtc = now;
    }

    private void EnsureComplete(IReadOnlyCollection<InstructorDocument> documents)
    {
        if (Id <= 0 || ProfessionalTitle.Length == 0 || Bio.Length < 200 || Expertise.Length == 0 ||
            Education.Length == 0 || ProfessionalExperience.Length == 0 || TeachingExperience.Length == 0 ||
            TeachingLanguages.Length == 0 || !IsHttpsUrl(EvidenceUrl) || !IsHttpsUrl(TeachingDemoUrl) ||
            string.IsNullOrWhiteSpace(TermsVersion) || TermsAcceptedAtUtc is null)
            throw new InvalidOperationException("Application qualifications or terms are incomplete.");
        if (documents.Count(d => d.DocumentType == InstructorDocumentType.Resume) != 1 ||
            documents.Count(d => d.DocumentType == InstructorDocumentType.Certificate) > 5 ||
            documents.Any(d => d.ApplicationId != Id || d.Id <= 0 || d.ScanStatus != InstructorDocumentScanStatus.Clean))
            throw new InvalidOperationException("Exactly one clean CV and up to five clean certificates are required.");
    }

    private void RequireStatus(InstructorApplicationStatus expected)
    {
        if (Status != expected) throw new InvalidOperationException($"Application must be {expected}.");
    }
    private void RequireTime(DateTime now)
    {
        RequireUtc(now);
        if (now < UpdatedAtUtc) throw new ArgumentException("Application time cannot move backwards.");
    }
    internal static void RequireUtc(DateTime now)
    {
        if (now.Kind != DateTimeKind.Utc) throw new ArgumentException("UTC time is required.");
    }
    internal static string Bounded(string? value, int max)
    {
        var trimmed = value?.Trim() ?? "";
        if (trimmed.Length > max) throw new ArgumentException($"Maximum length is {max}.");
        return trimmed;
    }
    private static bool IsHttpsUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(uri.Host) && string.IsNullOrEmpty(uri.UserInfo);
}
