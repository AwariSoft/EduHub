using System.Data;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Data.Storage;
using EduHub.Services.Abstractions;
using EduHub.Services.Common;
using EduHub.Services.Exceptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduHub.Services.InstructorVerification;

public sealed record VerificationQueueRow(int Id, int UserId, string Name, string Email, string Title,
    int Revision, InstructorApplicationStatus Status, DateTime SubmittedAtUtc);
public sealed record VerificationQueue(IReadOnlyList<VerificationQueueRow> Rows, int Page, bool HasNext,
    InstructorApplicationStatus? Status, int LegacyPendingCount);
public sealed record VerificationReviewPage(InstructorApplication Application, string Name, string Email,
    bool ApplicantActive, IReadOnlyList<InstructorDocumentInfo> Documents, InstructorReview? Decision,
    IReadOnlyList<ApplicantRevision> History, bool DownloadsEnabled);

/// <summary>Administrative access to submitted revisions only. The application is the immutable review subject.</summary>
public sealed class InstructorReviewService(ApplicationDbContext db, UserManager<ApplicationUser> users,
    ICurrentUser caller, IClock clock, IInstructorDocumentStorage storage,
    IOptions<InstructorApplicationOptions> options, IOptions<InstructorDocumentOptions> documentOptions,
    InstructorApplicationNotifications notifications)
{
    public async Task<VerificationQueue> ListAsync(InstructorApplicationStatus? status, int page, CancellationToken ct = default)
    {
        await RequireAdminAsync(ct);
        if (status.HasValue && (!Enum.IsDefined(status.Value) || status == InstructorApplicationStatus.Draft))
            throw new ArgumentException("Invalid review status.");
        page = Math.Clamp(page, 1, 10000);
        var query = db.InstructorApplications.AsNoTracking().Where(a => a.Status != InstructorApplicationStatus.Draft);
        query = status is InstructorApplicationStatus selected ? query.Where(a => a.Status == selected) : query.Where(a =>
            a.Status == InstructorApplicationStatus.Submitted || a.Status == InstructorApplicationStatus.UnderReview);
        var rows = await (from a in query join u in db.ApplicationUsers.AsNoTracking() on a.ApplicantUserId equals u.Id
            orderby a.SubmittedAtUtc, a.Id
            select new VerificationQueueRow(a.Id, u.Id, u.DisplayName, u.Email ?? "", a.ProfessionalTitle,
                a.Revision, a.Status, a.SubmittedAtUtc ?? a.CreatedAtUtc)).Skip((page - 1) * 25).Take(26).ToListAsync(ct);
        var legacy = await db.InstructorProfiles.CountAsync(p => p.ApprovalStatus == InstructorApprovalStatus.Pending &&
            !db.InstructorApplications.Any(a => a.ApplicantUserId == p.InstructorProfileId), ct);
        return new(rows.Take(25).ToArray(), page, rows.Count > 25, status, legacy);
    }

    public async Task<VerificationReviewPage> GetAsync(int id, CancellationToken ct = default)
    {
        await RequireAdminAsync(ct);
        var app = await db.InstructorApplications.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id && a.Status != InstructorApplicationStatus.Draft, ct)
            ?? throw new NotFoundException();
        var applicant = await db.ApplicationUsers.AsNoTracking().SingleAsync(u => u.Id == app.ApplicantUserId, ct);
        var docs = await db.InstructorDocuments.AsNoTracking().Where(d => d.ApplicationId == id).OrderBy(d => d.Id)
            .Select(d => new InstructorDocumentInfo(d.Id, d.DocumentType, d.OriginalFileName, d.ContentType, d.SizeBytes, d.ScanStatus, d.UploadedAtUtc)).ToListAsync(ct);
        var decision = await db.InstructorReviews.AsNoTracking().SingleOrDefaultAsync(r => r.ApplicationId == id, ct);
        var history = await db.InstructorApplications.AsNoTracking().Where(a => a.ApplicantUserId == app.ApplicantUserId && a.Status != InstructorApplicationStatus.Draft)
            .OrderByDescending(a => a.Revision).Select(a => new ApplicantRevision(a.Id, a.Revision, a.Status, a.UpdatedAtUtc)).ToListAsync(ct);
        return new(app, applicant.DisplayName, applicant.Email ?? "", applicant.IsActive && applicant.EmailConfirmed,
            docs, decision, history, documentOptions.Value.Enabled && documentOptions.Value.UseSignedScanReceipts && storage.ScanConfigured);
    }

    public async Task EnsureDownloadAsync(int applicationId, int documentId, CancellationToken ct = default)
    {
        await RequireAdminAsync(ct);
        if (!await (from d in db.InstructorDocuments join a in db.InstructorApplications on d.ApplicationId equals a.Id
            where a.Id == applicationId && d.Id == documentId && a.Status != InstructorApplicationStatus.Draft select d.Id).AnyAsync(ct))
            throw new NotFoundException();
    }

    public async Task BeginAsync(int id, string? version, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var actor = await RequireAdminAsync(ct);
        var app = await LoadAsync(id, version, actor, ct);
        if (app.Status != InstructorApplicationStatus.Submitted) throw new ConflictException("Only submitted applications can enter review.");
        var now = clock.UtcNow;
        app.BeginReview(now);
        Audit(actor, id, "instructor-review-started", null, now);
        await PersistAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task DecideAsync(int id, string? version, InstructorReviewDecision decision, InstructorEvaluation scores,
        bool evidenceVerified, string? reason, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(decision) || !scores.IsValid || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000)
            throw new ArgumentException("Enter a valid decision, scores and an applicant-facing reason of up to 1000 characters.");
        if (decision == InstructorReviewDecision.Approve && (!scores.MeetsApprovalThreshold || !evidenceVerified))
            throw new ConflictException("Approval requires verified evidence, at least 75 overall and at least 20 for teaching.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var actor = await RequireAdminAsync(ct);
        var app = await LoadAsync(id, version, actor, ct);
        if (app.Status != InstructorApplicationStatus.UnderReview) throw new ConflictException("Begin review before recording a decision.");
        var applicant = await db.ApplicationUsers.SingleOrDefaultAsync(u => u.Id == app.ApplicantUserId, ct) ?? throw new NotFoundException();
        var roles = await RolesAsync(applicant.Id, ct);
        if (roles.Count != 1 || roles[0] != RoleNames.Student) throw new ConflictException("The applicant no longer has the Student role.");
        var profile = await db.InstructorProfiles.SingleOrDefaultAsync(p => p.InstructorProfileId == applicant.Id, ct);
        if (profile?.ApprovalStatus == InstructorApprovalStatus.Approved) throw new ConflictException("The applicant is already approved.");
        var docs = await db.InstructorDocuments.Where(d => d.ApplicationId == id).ToListAsync(ct);
        if (decision == InstructorReviewDecision.Approve)
        {
            if (!applicant.IsActive || !applicant.EmailConfirmed) throw new ConflictException("The applicant account must be active and verified.");
            if (!documentOptions.Value.Enabled || !documentOptions.Value.UseSignedScanReceipts || !storage.ScanConfigured)
                throw new ConflictException("Document scanning is unavailable.");
            foreach (var doc in docs)
                if (doc.ScanStatus != InstructorDocumentScanStatus.Clean || await storage.GetScanVerdictAsync(doc, ct) != DocumentScanVerdict.Clean)
                    throw new ConflictException("All supporting documents must still have clean scan results.");
        }
        var now = clock.UtcNow;
        InstructorReview review;
        try { review = app.Decide(actor, decision, scores, evidenceVerified, reason, docs, now); }
        catch (InvalidOperationException ex) { throw new ConflictException(ex.Message); }
        db.InstructorReviews.Add(review);
        if (decision == InstructorReviewDecision.Approve)
        {
            if (profile is null)
            {
                profile = new InstructorProfile { InstructorProfileId = applicant.Id };
                db.InstructorProfiles.Add(profile);
            }
            profile.Bio = app.Bio;
            profile.ProfessionalTitle = app.ProfessionalTitle;
            profile.Expertise = app.Expertise;
            // Private evidence links are deliberately NOT copied to the public profile.
            profile.ApprovalStatus = InstructorApprovalStatus.Approved;
            profile.AppliedAtUtc = app.SubmittedAtUtc ?? app.CreatedAtUtc;
            profile.DecidedAtUtc = now;
            // UserManager uses the same scoped DbContext and transaction. Every result must succeed.
            await PersistAsync(ct);
            EnsureIdentity(await users.RemoveFromRoleAsync(applicant, RoleNames.Student));
            EnsureIdentity(await users.AddToRoleAsync(applicant, RoleNames.Instructor));
            EnsureIdentity(await users.UpdateSecurityStampAsync(applicant));
        }
        else if (decision == InstructorReviewDecision.Reject && profile?.ApprovalStatus == InstructorApprovalStatus.Pending)
        {
            profile.ApprovalStatus = InstructorApprovalStatus.Rejected;
            profile.DecidedAtUtc = now;
        }
        Audit(actor, id, decision switch { InstructorReviewDecision.Approve => "instructor-approved",
            InstructorReviewDecision.Reject => "instructor-rejected", _ => "instructor-changes-requested" }, reason.Trim(), now);
        notifications.Add(app);
        await PersistAsync(ct);
        await tx.CommitAsync(ct);
        await notifications.SendAfterCommitAsync(app, ct);
    }

    private async Task<int> RequireAdminAsync(CancellationToken ct)
    {
        if (!options.Value.Enabled || !caller.IsAuthenticated || caller.Role != RoleNames.Admin || caller.UserId is not int id)
            throw new ForbiddenException();
        if (!await db.ApplicationUsers.AsNoTracking().AnyAsync(u => u.Id == id && u.IsActive && u.EmailConfirmed, ct))
            throw new ForbiddenException();
        var roles = await RolesAsync(id, ct);
        if (roles.Count != 1 || roles[0] != RoleNames.Admin) throw new ForbiddenException();
        return id;
    }

    private Task<List<string?>> RolesAsync(int id, CancellationToken ct) => (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
        where ur.UserId == id select r.Name).ToListAsync(ct);

    private async Task<InstructorApplication> LoadAsync(int id, string? version, int actor, CancellationToken ct)
    {
        var app = await db.InstructorApplications.SingleOrDefaultAsync(a => a.Id == id && a.Status != InstructorApplicationStatus.Draft, ct)
            ?? throw new NotFoundException();
        if (app.ApplicantUserId == actor) throw new ForbiddenException();
        if (version != Convert.ToBase64String(app.RowVersion)) throw new ConflictException("The application changed. Reload before making a decision.");
        return app;
    }

    private void Audit(int actor, int id, string action, string? reason, DateTime now) => db.Add(new AdminAuditEntry
    { ActorId = actor, Action = action, Subject = $"InstructorApplication:{id}", Reason = reason, OccurredAtUtc = now });

    private async Task PersistAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlErrors.IsUniqueViolation(ex))
        { throw new ConflictException(); }
    }

    private static void EnsureIdentity(IdentityResult result)
    {
        if (!result.Succeeded) throw new ConflictException("The role transition could not be completed. No decision was saved.");
    }
}
