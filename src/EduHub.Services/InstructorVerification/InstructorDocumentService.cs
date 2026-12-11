using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Data.Storage;
using EduHub.Services.Abstractions;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduHub.Services.InstructorVerification;

public sealed class InstructorDocumentOptions
{
    public const string Section = "InstructorDocuments";
    // Explicit opt-in: only a signed receipt for the current blob ETag authorizes evidence.
    public bool Enabled { get; set; }
    public bool UseSignedScanReceipts { get; set; }
}

public sealed record InstructorDocumentInfo(int Id, InstructorDocumentType DocumentType, string OriginalFileName,
    string ContentType, long SizeBytes, InstructorDocumentScanStatus ScanStatus, DateTime UploadedAtUtc);
public sealed record InstructorDocumentDownload(byte[] Content, string ContentType, string FileName);

/// <summary>All evidence access uses database-backed actor/ownership checks. No HTTP routes in 04C.</summary>
public sealed class InstructorDocumentService(ApplicationDbContext db, IInstructorDocumentStorage storage,
    ICurrentUser caller, IClock clock, IOptions<InstructorDocumentOptions> options, ILogger<InstructorDocumentService> log)
{
    public bool ScannerConfigured => options.Value.Enabled && options.Value.UseSignedScanReceipts && storage.ScanConfigured;

    public async Task<InstructorDocumentInfo> UploadAsync(int applicationId, InstructorDocumentType type,
        string fileName, Stream content, CancellationToken ct = default)
    {
        EnsureEnabled();
        var app = await OwnerDraftAsync(applicationId, ct);
        if (!Enum.IsDefined(type)) throw new ArgumentException("Invalid evidence type.");
        var existing = await db.InstructorDocuments.AsNoTracking().Where(d => d.ApplicationId == app.Id)
            .Select(d => d.DocumentType).ToListAsync(ct);
        if ((type == InstructorDocumentType.Resume && existing.Contains(type)) ||
            (type == InstructorDocumentType.Certificate && existing.Count(t => t == type) >= 5))
            throw new ConflictException("Remove an existing document before adding another.");
        var bytes = await InstructorDocumentValidation.ReadBoundedAsync(content, ct);
        var mime = InstructorDocumentValidation.Validate(type, fileName, bytes);
        var doc = InstructorDocument.Create(app, type, fileName, mime, bytes.LongLength, clock.UtcNow);
        Touch(app);
        // Upload first; private, immutable object. It remains inaccessible until a DB row and clean verdict exist.
        try { await storage.UploadAsync(doc, bytes, ct); }
        catch (Exception)
        {
            db.ChangeTracker.Clear();
            // A timed-out upload may have succeeded; reconcile after a grace period, never blindly delete.
            log.LogWarning("Evidence upload failed for application {ApplicationId}; check for orphan storage.", app.Id);
            throw;
        }
        db.InstructorDocuments.Add(doc);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            // EF's failed optimistic update rolls back the SaveChanges transaction.
            db.ChangeTracker.Clear();
            await CleanupAsync(doc);
            throw new ConflictException();
        }
        catch (Exception)
        {
            // Unknown commit outcome: do not delete an object that might now have a committed reference.
            // Operators reconcile orphan keys against the database after a grace period.
            log.LogWarning("Evidence upload persistence failed for application {ApplicationId}; reconcile orphan storage.", app.Id);
            db.ChangeTracker.Clear();
            throw;
        }
        log.LogInformation("Evidence {DocumentId} uploaded by applicant {ActorId}.", doc.Id, app.ApplicantUserId);
        return Info(doc);
    }

    public async Task<IReadOnlyList<InstructorDocumentInfo>> ListAsync(int applicationId, CancellationToken ct = default)
    {
        EnsureEnabled();
        var actor = await ActorAsync(ct);
        var app = await db.InstructorApplications.AsNoTracking().SingleOrDefaultAsync(a => a.Id == applicationId, ct)
            ?? throw new NotFoundException();
        EnsureVisible(app, actor);
        var docs = await db.InstructorDocuments.AsNoTracking().Where(d => d.ApplicationId == app.Id).OrderBy(d => d.Id).ToListAsync(ct);
        return docs.Select(Info).ToArray();
    }

    public async Task<InstructorDocumentInfo> RefreshScanAsync(int documentId, CancellationToken ct = default)
    {
        EnsureEnabled();
        var doc = await db.InstructorDocuments.SingleOrDefaultAsync(d => d.Id == documentId, ct) ?? throw new NotFoundException();
        var app = await OwnerDraftAsync(doc.ApplicationId, ct);
        if (doc.ScanStatus == InstructorDocumentScanStatus.Rejected || !ScannerConfigured) return Info(doc);
        var verdict = await storage.GetScanVerdictAsync(doc, ct);
        // A previously clean draft can lose its receipt (replacement, key rotation, revocation).
        // Downgrade it rather than leave the UI showing an outdated clean status.
        if (doc.ScanStatus == InstructorDocumentScanStatus.Clean && verdict != DocumentScanVerdict.Clean)
            doc.InvalidateCleanScan(clock.UtcNow, verdict == DocumentScanVerdict.Rejected);
        else if (doc.ScanStatus == InstructorDocumentScanStatus.PendingScan && (verdict is DocumentScanVerdict.Clean or DocumentScanVerdict.Rejected))
            doc.RecordScanResult(verdict == DocumentScanVerdict.Clean, clock.UtcNow);
        else return Info(doc);
        Touch(app);
        await SaveWithConcurrencyAsync(ct);
        log.LogInformation("Evidence {DocumentId} scan state changed to {ScanStatus}.", doc.Id, doc.ScanStatus);
        return Info(doc);
    }

    public async Task<InstructorDocumentDownload> DownloadAsync(int documentId, CancellationToken ct = default)
    {
        EnsureEnabled();
        var actor = await ActorAsync(ct);
        var doc = await db.InstructorDocuments.AsNoTracking().SingleOrDefaultAsync(d => d.Id == documentId, ct) ?? throw new NotFoundException();
        var app = await db.InstructorApplications.AsNoTracking().SingleOrDefaultAsync(a => a.Id == doc.ApplicationId, ct) ?? throw new NotFoundException();
        EnsureVisible(app, actor);
        if (!ScannerConfigured || doc.ScanStatus != InstructorDocumentScanStatus.Clean ||
            await storage.GetScanVerdictAsync(doc, ct) != DocumentScanVerdict.Clean)
            throw new NotFoundException();
        var bytes = await storage.DownloadCleanAsync(doc, ct);
        if (bytes.LongLength != doc.SizeBytes || InstructorDocumentValidation.Validate(doc.DocumentType, doc.OriginalFileName, bytes) != doc.ContentType)
            throw new InvalidOperationException("Evidence validation failed.");
        var extension = doc.ContentType switch { "application/pdf" => ".pdf", "image/jpeg" => ".jpg", "image/png" => ".png", _ => throw new InvalidOperationException() };
        // Generated attachment filename, never a user-controlled header or public URL.
        log.LogInformation("Evidence {DocumentId} downloaded by {ActorId}.", doc.Id, actor.Id);
        return new InstructorDocumentDownload(bytes, doc.ContentType, $"document-{doc.Id}{extension}");
    }

    public async Task RemoveAsync(int documentId, CancellationToken ct = default)
    {
        EnsureEnabled();
        var doc = await db.InstructorDocuments.SingleOrDefaultAsync(d => d.Id == documentId, ct) ?? throw new NotFoundException();
        var app = await OwnerDraftAsync(doc.ApplicationId, ct);
        Touch(app);
        db.InstructorDocuments.Remove(doc);
        await SaveWithConcurrencyAsync(ct);
        // Metadata was removed successfully. If storage cleanup fails, the blob stays private and orphaned.
        await CleanupAsync(doc);
        log.LogInformation("Evidence {DocumentId} removed by applicant {ActorId}.", doc.Id, app.ApplicantUserId);
    }

    // For 04D: use this in the same DbContext as Submit + SaveChanges, loading the application FIRST.
    // The application rowversion changes on every evidence mutation so concurrent writes fail.
    public async Task<IReadOnlyList<InstructorDocument>> GetVerifiedDocumentsForSubmissionAsync(int applicationId, CancellationToken ct = default)
    {
        EnsureEnabled();
        var app = await OwnerDraftAsync(applicationId, ct);
        var docs = await db.InstructorDocuments.Where(d => d.ApplicationId == app.Id).ToListAsync(ct);
        if (!ScannerConfigured) throw new ConflictException("Document scanning is not configured.");
        foreach (var doc in docs)
            if (doc.ScanStatus != InstructorDocumentScanStatus.Clean || await storage.GetScanVerdictAsync(doc, ct) != DocumentScanVerdict.Clean)
                throw new ConflictException("All evidence must have a current clean scan result.");
        return docs; // domain Submit still checks required CV/counts/terms/qualifications
    }

    private void EnsureEnabled()
    {
        if (!options.Value.Enabled) throw new ForbiddenException("Instructor document storage is disabled.");
    }

    private async Task<(int Id, string Role)> ActorAsync(CancellationToken ct)
    {
        if (!caller.IsAuthenticated || caller.UserId is not int id || caller.Role is not string role ||
            !RoleNames.All.Contains(role)) throw new ForbiddenException();
        var active = await db.ApplicationUsers.AsNoTracking().AnyAsync(u => u.Id == id && u.IsActive && u.EmailConfirmed, ct);
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
            where ur.UserId == id select r.Name).ToListAsync(ct);
        if (!active || roles.Count != 1 || roles[0] != role) throw new ForbiddenException();
        return (id, role);
    }

    private async Task<InstructorApplication> OwnerDraftAsync(int applicationId, CancellationToken ct)
    {
        var actor = await ActorAsync(ct);
        var app = await db.InstructorApplications.SingleOrDefaultAsync(a => a.Id == applicationId && a.ApplicantUserId == actor.Id, ct)
            ?? throw new NotFoundException();
        if (actor.Role != RoleNames.Student) throw new ForbiddenException();
        if (app.Status != InstructorApplicationStatus.Draft) throw new ConflictException("Submitted evidence is read-only.");
        return app;
    }

    private static void EnsureVisible(InstructorApplication app, (int Id, string Role) actor)
    {
        if (app.ApplicantUserId == actor.Id) return;
        // Administrators review only submitted/history evidence, not an unsubmitted private draft.
        if (actor.Role == RoleNames.Admin && app.Status != InstructorApplicationStatus.Draft) return;
        throw new NotFoundException();
    }

    private void Touch(InstructorApplication app)
    {
        app.TouchDraft(clock.UtcNow);
        db.Entry(app).Property(a => a.UpdatedAtUtc).IsModified = true; // even if clock is unchanged
    }

    private async Task SaveWithConcurrencyAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); throw new ConflictException(); }
    }

    private async Task CleanupAsync(InstructorDocument doc)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await storage.DeleteAsync(doc, timeout.Token);
        }
        catch (Exception) { log.LogWarning("Evidence cleanup failed for application {ApplicationId}, document {DocumentId}; reconcile orphan storage.", doc.ApplicationId, doc.Id); }
    }

    private static InstructorDocumentInfo Info(InstructorDocument d) => new(d.Id, d.DocumentType, d.OriginalFileName,
        d.ContentType, d.SizeBytes, d.ScanStatus, d.UploadedAtUtc);
}
