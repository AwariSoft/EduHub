using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Services.Abstractions;
using EduHub.Services.Common;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduHub.Services.InstructorVerification;

public sealed class InstructorApplicationOptions
{
    public const string Section = "InstructorVerification";
    public bool Enabled { get; set; }
}

public sealed record ApplicantRevision(int Id, int Revision, InstructorApplicationStatus Status, DateTime UpdatedAtUtc);
public sealed record ApplicantWorkspace(InstructorApplication? Application, IReadOnlyList<ApplicantRevision> History,
    IReadOnlyList<InstructorDocumentInfo> Documents, string? DecisionReason, bool LegacyPending, bool LegacyApproved,
    bool DocumentsEnabled, bool ScannerConfigured);

/// <summary>Applicant-only workflow. All mutations require a current active, confirmed Student account.</summary>
public sealed class InstructorApplicationService(ApplicationDbContext db, ICurrentUser caller, IClock clock,
    InstructorDocumentService documents, IOptions<InstructorApplicationOptions> options,
    IOptions<InstructorDocumentOptions> documentOptions, InstructorApplicationNotifications notifications)
{
    public const string TermsVersion = "instructor-declaration-v1";
    public bool Enabled => options.Value.Enabled;

    public async Task<ApplicantWorkspace> GetAsync(CancellationToken ct = default)
    {
        var userId = await ActorAsync(false, ct);
        var query = db.InstructorApplications.AsNoTracking().Where(a => a.ApplicantUserId == userId);
        var app = await query.OrderByDescending(a => a.Revision).FirstOrDefaultAsync(ct);
        var history = await query.OrderByDescending(a => a.Revision)
            .Select(a => new ApplicantRevision(a.Id, a.Revision, a.Status, a.UpdatedAtUtc)).ToListAsync(ct);
        var profile = await db.InstructorProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.InstructorProfileId == userId, ct);
        IReadOnlyList<InstructorDocumentInfo> evidence = [];
        string? reason = null;
        if (app is not null)
        {
            // Metadata is safe to display to its owner even when storage is disabled; no blob keys exposed.
            evidence = await db.InstructorDocuments.AsNoTracking().Where(d => d.ApplicationId == app.Id).OrderBy(d => d.Id)
                .Select(d => new InstructorDocumentInfo(d.Id, d.DocumentType, d.OriginalFileName, d.ContentType,
                    d.SizeBytes, d.ScanStatus, d.UploadedAtUtc)).ToListAsync(ct);
            reason = await db.InstructorReviews.AsNoTracking().Where(r => r.ApplicationId == app.Id)
                .Select(r => r.Reason).SingleOrDefaultAsync(ct);
        }
        return new(app, history, evidence, reason, profile?.ApprovalStatus == InstructorApprovalStatus.Pending,
            profile?.ApprovalStatus == InstructorApprovalStatus.Approved, documentOptions.Value.Enabled,
            documentOptions.Value.Enabled && documentOptions.Value.TrustDefenderIndexTags);
    }

    public async Task StartAsync(int applicationId, string? version, CancellationToken ct = default)
    {
        var userId = await ActorAsync(true, ct);
        // Separate writes in one transaction: free the filtered active index before inserting a new revision.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var latest = await db.InstructorApplications.Where(a => a.ApplicantUserId == userId)
                .OrderByDescending(a => a.Revision).FirstOrDefaultAsync(ct);
            InstructorApplication draft;
            if (latest is null)
            {
                if (applicationId != 0) throw new ConflictException();
                draft = InstructorApplication.CreateDraft(userId, 1, clock.UtcNow);
            }
            else
            {
                if (latest.Id != applicationId) throw new ConflictException();
                CheckVersion(latest, version);
                if (latest.Status is not (InstructorApplicationStatus.Rejected or InstructorApplicationStatus.ChangesRequired))
                    throw new ConflictException("An application already exists. Open it instead.");
                draft = latest.CreateNextRevision(clock.UtcNow);
                await db.SaveChangesAsync(ct);
            }
            db.InstructorApplications.Add(draft);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlErrors.IsUniqueViolation(ex))
        { db.ChangeTracker.Clear(); throw new ConflictException(); }
    }

    // Only the fields belonging to the posted step are changed. Other saved steps cannot be overwritten.
    public async Task SaveStepAsync(int applicationId, string? version, int step, InstructorQualifications input, CancellationToken ct = default)
    {
        var app = await DraftAsync(applicationId, version, ct);
        var current = new InstructorQualifications(app.ProfessionalTitle, app.Bio, app.Expertise, app.YearsOfExperience,
            app.Education, app.ProfessionalExperience, app.TeachingExperience, app.TeachingLanguages, app.EvidenceUrl, app.TeachingDemoUrl);
        var updated = step switch
        {
            1 => current with { ProfessionalTitle = input.ProfessionalTitle, Bio = input.Bio, Expertise = input.Expertise,
                YearsOfExperience = input.YearsOfExperience },
            2 => current with { Education = input.Education, ProfessionalExperience = input.ProfessionalExperience,
                TeachingExperience = input.TeachingExperience, TeachingLanguages = input.TeachingLanguages },
            3 => current with { EvidenceUrl = input.EvidenceUrl, TeachingDemoUrl = input.TeachingDemoUrl },
            _ => throw new ArgumentException("Invalid application step.")
        };
        app.UpdateQualifications(updated, clock.UtcNow);
        db.Entry(app).Property(a => a.UpdatedAtUtc).IsModified = true;
        await SaveAsync(ct);
    }

    public async Task SubmitAsync(int applicationId, string? version, bool acceptTerms, CancellationToken ct = default)
    {
        if (!acceptTerms) throw new ArgumentException("Accept the instructor declaration before submitting.");
        // Load tracked application before reading evidence. 04C updates its rowversion on every evidence mutation.
        var app = await DraftAsync(applicationId, version, ct);
        var evidence = await documents.GetVerifiedDocumentsForSubmissionAsync(app.Id, ct);
        app.AcceptTerms(TermsVersion, clock.UtcNow);
        app.Submit(evidence, clock.UtcNow);
        notifications.Add(app);
        await SaveAsync(ct);
        await notifications.SendAfterCommitAsync(app, ct);
        // No profile or role changes here. Approval belongs to 04E.
    }

    public async Task EnsureDocumentActorAsync(CancellationToken ct = default) => _ = await ActorAsync(true, ct);

    private async Task<InstructorApplication> DraftAsync(int applicationId, string? version, CancellationToken ct)
    {
        var userId = await ActorAsync(true, ct);
        var app = await db.InstructorApplications.SingleOrDefaultAsync(a => a.Id == applicationId && a.ApplicantUserId == userId, ct)
            ?? throw new NotFoundException();
        CheckVersion(app, version);
        if (app.Status != InstructorApplicationStatus.Draft) throw new ConflictException("Only drafts can be edited.");
        return app;
    }

    private static void CheckVersion(InstructorApplication app, string? version)
    {
        if (version != Convert.ToBase64String(app.RowVersion)) throw new ConflictException("The application changed. Reload and try again.");
    }

    private async Task<int> ActorAsync(bool mutation, CancellationToken ct)
    {
        if (!Enabled || !caller.IsAuthenticated || caller.UserId is not int id ||
            caller.Role is not (RoleNames.Student or RoleNames.Instructor)) throw new ForbiddenException();
        var active = await db.ApplicationUsers.AsNoTracking().AnyAsync(u => u.Id == id && u.IsActive && u.EmailConfirmed, ct);
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
            where ur.UserId == id select r.Name).ToListAsync(ct);
        if (!active || roles.Count != 1 || roles[0] != caller.Role) throw new ForbiddenException();
        if (mutation && (caller.Role != RoleNames.Student || await db.InstructorProfiles.AsNoTracking()
            .AnyAsync(p => p.InstructorProfileId == id && p.ApprovalStatus == InstructorApprovalStatus.Approved, ct)))
            throw new ForbiddenException();
        return id;
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); throw new ConflictException(); }
    }
}
