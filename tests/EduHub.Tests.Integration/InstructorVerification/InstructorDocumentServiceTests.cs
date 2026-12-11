using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Data.Storage;
using EduHub.Services.Abstractions;
using EduHub.Services.Exceptions;
using EduHub.Services.InstructorVerification;
using EduHub.Tests.Integration.Commerce;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EduHub.Tests.Integration.InstructorVerification;

public sealed class InstructorDocumentServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] Pdf = "%PDF-1.7\nTest fixture\n%%EOF"u8.ToArray();
    private static readonly InstructorQualifications Complete = new("Developer", new string('a', 200), "C#", 3,
        "Self-taught", "Projects", "No formal teaching", "English", "https://example.test/portfolio", "https://example.test/demo");

    [Fact]
    public async Task Only_current_owner_can_upload_and_read_clean_evidence()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var (app, owner, other, admin) = await SetupAsync(db);
        var store = new FakeStorage();
        var service = Service(db, store, owner);
        await Assert.ThrowsAsync<NotFoundException>(() => Upload(Service(db, store, other), app.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => Upload(Service(db, store, admin, RoleNames.Admin), app.Id));
        Assert.Empty(store.Objects);
        var doc = await Upload(service, app.Id);
        Assert.Equal(InstructorDocumentScanStatus.PendingScan, doc.ScanStatus);
        Assert.Single(store.Objects);
        await Assert.ThrowsAsync<NotFoundException>(() => service.DownloadAsync(doc.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => Service(db, store, other).RefreshScanAsync(doc.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => Service(db, store, admin, RoleNames.Admin).ListAsync(app.Id));
        Assert.Equal(InstructorDocumentScanStatus.PendingScan, (await service.RefreshScanAsync(doc.Id)).ScanStatus);
        store.Verdict = DocumentScanVerdict.Clean;
        Assert.Equal(InstructorDocumentScanStatus.Clean, (await service.RefreshScanAsync(doc.Id)).ScanStatus);
        Assert.Equal(Pdf, (await service.DownloadAsync(doc.Id)).Content);
        Assert.Equal($"document-{doc.Id}.pdf", (await service.DownloadAsync(doc.Id)).FileName);
        await Assert.ThrowsAsync<NotFoundException>(() => Service(db, store, other).DownloadAsync(doc.Id));
        app.Submit(await service.GetVerifiedDocumentsForSubmissionAsync(app.Id), Now);
        await db.SaveChangesAsync();
        Assert.Equal(Pdf, (await Service(db, store, admin, RoleNames.Admin).DownloadAsync(doc.Id)).Content);
        await Assert.ThrowsAsync<ConflictException>(() => service.RemoveAsync(doc.Id));
        await Assert.ThrowsAsync<ConflictException>(() => Upload(service, app.Id, InstructorDocumentType.Certificate));
        store.Verdict = DocumentScanVerdict.Pending;
        await Assert.ThrowsAsync<NotFoundException>(() => service.DownloadAsync(doc.Id));
    }

    [Fact]
    public async Task Disabled_scanner_and_malicious_evidence_never_unlock_download()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var (app, owner, _, _) = await SetupAsync(db);
        var store = new FakeStorage { Verdict = DocumentScanVerdict.Clean };
        var disabled = Service(db, store, owner, enabled: false);
        await Assert.ThrowsAsync<ForbiddenException>(() => Upload(disabled, app.Id));
        var noScanner = Service(db, store, owner, trust: false);
        var doc = await Upload(noScanner, app.Id);
        Assert.Equal(InstructorDocumentScanStatus.PendingScan, (await noScanner.RefreshScanAsync(doc.Id)).ScanStatus);
        await Assert.ThrowsAsync<ConflictException>(() => noScanner.GetVerifiedDocumentsForSubmissionAsync(app.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => noScanner.DownloadAsync(doc.Id));
        var service = Service(db, store, owner);
        store.Verdict = DocumentScanVerdict.Rejected;
        Assert.Equal(InstructorDocumentScanStatus.Rejected, (await service.RefreshScanAsync(doc.Id)).ScanStatus);
        await Assert.ThrowsAsync<NotFoundException>(() => service.DownloadAsync(doc.Id));
        await Assert.ThrowsAsync<ConflictException>(() => service.GetVerifiedDocumentsForSubmissionAsync(app.Id));
        await service.RemoveAsync(doc.Id);
        Assert.Empty(store.Objects);
        Assert.Empty(await db.InstructorDocuments.ToListAsync());
        Assert.Equal(InstructorDocumentScanStatus.PendingScan, (await Upload(service, app.Id)).ScanStatus);
    }

    [Fact]
    public async Task Previously_clean_draft_is_downgraded_when_receipt_disappears()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var (app, owner, _, _) = await SetupAsync(db);
        var store = new FakeStorage { Verdict = DocumentScanVerdict.Clean };
        var service = Service(db, store, owner);
        var doc = await Upload(service, app.Id);
        Assert.Equal(InstructorDocumentScanStatus.Clean, (await service.RefreshScanAsync(doc.Id)).ScanStatus);
        store.Verdict = DocumentScanVerdict.Pending;
        Assert.Equal(InstructorDocumentScanStatus.PendingScan, (await service.RefreshScanAsync(doc.Id)).ScanStatus);
        Assert.Null((await db.InstructorDocuments.SingleAsync(d => d.Id == doc.Id)).ScannedAtUtc);
        await Assert.ThrowsAsync<ConflictException>(() => service.GetVerifiedDocumentsForSubmissionAsync(app.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => service.DownloadAsync(doc.Id));
        store.Verdict = DocumentScanVerdict.Clean;
        Assert.Equal(InstructorDocumentScanStatus.Clean, (await service.RefreshScanAsync(doc.Id)).ScanStatus);
        store.Verdict = DocumentScanVerdict.Rejected;
        Assert.Equal(InstructorDocumentScanStatus.Rejected, (await service.RefreshScanAsync(doc.Id)).ScanStatus);
    }

    [Fact]
    public async Task Limits_and_invalid_payloads_are_enforced_before_storage()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var (app, owner, _, _) = await SetupAsync(db);
        var store = new FakeStorage(); var service = Service(db, store, owner);
        using var bad = new MemoryStream("invalid"u8.ToArray());
        await Assert.ThrowsAsync<ArgumentException>(() => service.UploadAsync(app.Id, InstructorDocumentType.Resume, "cv.pdf", bad));
        Assert.Empty(store.Objects);
        await Upload(service, app.Id);
        await Assert.ThrowsAsync<ConflictException>(() => Upload(service, app.Id));
        for (var i = 0; i < 5; i++) await Upload(service, app.Id, InstructorDocumentType.Certificate);
        await Assert.ThrowsAsync<ConflictException>(() => Upload(service, app.Id, InstructorDocumentType.Certificate));
        Assert.Equal(6, store.Objects.Count);
        Assert.Equal(6, (await service.ListAsync(app.Id)).Count);
    }

    [Fact]
    public async Task Stale_role_and_inactive_user_are_denied()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var (app, owner, other, _) = await SetupAsync(db);
        var store = new FakeStorage(); var service = Service(db, store, owner);
        var doc = await Upload(service, app.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => Service(db, store, other, RoleNames.Admin).DownloadAsync(doc.Id));
        var user = await db.ApplicationUsers.SingleAsync(u => u.Id == owner);
        user.IsActive = false; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ForbiddenException>(() => service.ListAsync(app.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.RemoveAsync(doc.Id));
    }

    [Fact]
    public async Task Evidence_upload_racing_draft_edit_fails_and_cleans_its_blob()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var (app, owner, _, _) = await SetupAsync(db);
        var store = new FakeStorage
        {
            AfterUpload = async () =>
            {
                await using var other = scratch.CreateContext();
                var changed = await other.InstructorApplications.SingleAsync(a => a.Id == app.Id);
                changed.UpdateQualifications(Complete with { ProfessionalTitle = "Changed" }, Now);
                await other.SaveChangesAsync();
            }
        };
        await Assert.ThrowsAsync<ConflictException>(() => Upload(Service(db, store, owner), app.Id));
        Assert.Empty(store.Objects);
        Assert.Empty(await db.InstructorDocuments.ToListAsync());
        Assert.Equal("Changed", (await db.InstructorApplications.SingleAsync()).ProfessionalTitle);
    }

    [Fact]
    public async Task Storage_failure_does_not_commit_document_metadata()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var (app, owner, _, _) = await SetupAsync(db);
        var store = new FakeStorage { FailUpload = true };
        await Assert.ThrowsAsync<IOException>(() => Upload(Service(db, store, owner), app.Id));
        await using var fresh = scratch.CreateContext();
        Assert.Empty(await fresh.InstructorDocuments.ToListAsync());
    }

    private static async Task<(InstructorApplication App, int Owner, int Other, int Admin)> SetupAsync(ApplicationDbContext db)
    {
        var student = new IdentityRole<int> { Name = RoleNames.Student, NormalizedName = "STUDENT" };
        var adminRole = new IdentityRole<int> { Name = RoleNames.Admin, NormalizedName = "ADMIN" };
        db.Roles.AddRange(student, adminRole);
        var users = Enumerable.Range(0, 3).Select(_ => new ApplicationUser { UserName = $"{Guid.NewGuid():N}@example.test", DisplayName = "Test", EmailConfirmed = true, IsActive = true, CreatedAtUtc = Now }).ToArray();
        db.ApplicationUsers.AddRange(users); await db.SaveChangesAsync();
        db.UserRoles.AddRange(new IdentityUserRole<int> { UserId = users[0].Id, RoleId = student.Id },
            new IdentityUserRole<int> { UserId = users[1].Id, RoleId = student.Id }, new IdentityUserRole<int> { UserId = users[2].Id, RoleId = adminRole.Id });
        var app = InstructorApplication.CreateDraft(users[0].Id, 1, Now);
        app.UpdateQualifications(Complete, Now); app.AcceptTerms("v1", Now);
        db.InstructorApplications.Add(app); await db.SaveChangesAsync();
        return (app, users[0].Id, users[1].Id, users[2].Id);
    }

    private static InstructorDocumentService Service(ApplicationDbContext db, FakeStorage storage, int userId,
        string role = RoleNames.Student, bool enabled = true, bool trust = true) =>
        new(db, storage, new Caller(userId, role), new Clock(), Options.Create(new InstructorDocumentOptions
        { Enabled = enabled, UseSignedScanReceipts = trust }), NullLogger<InstructorDocumentService>.Instance);

    private static async Task<InstructorDocumentInfo> Upload(InstructorDocumentService service, int appId, InstructorDocumentType type = InstructorDocumentType.Resume)
    {
        using var stream = new MemoryStream(Pdf);
        return await service.UploadAsync(appId, type, "file.pdf", stream);
    }
    private sealed record Caller(int Id, string CurrentRole) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public int? UserId => Id;
        public string? Role => CurrentRole;
    }
    private sealed class Clock : IClock { public DateTime UtcNow => Now; }
    private sealed class FakeStorage : IInstructorDocumentStorage
    {
        public bool ScanConfigured => true;
        public Dictionary<string, byte[]> Objects { get; } = new();
        public DocumentScanVerdict Verdict { get; set; }
        public bool FailUpload { get; init; }
        public Func<Task>? AfterUpload { get; init; }
        public async Task UploadAsync(InstructorDocument document, byte[] content, CancellationToken ct = default)
        {
            if (FailUpload) throw new IOException("Simulated storage failure");
            Objects.Add(document.BlobName, content);
            if (AfterUpload is not null) await AfterUpload();
        }
        public Task<DocumentScanVerdict> GetScanVerdictAsync(InstructorDocument document, CancellationToken ct = default) =>
            Task.FromResult(Objects.ContainsKey(document.BlobName) ? Verdict : DocumentScanVerdict.Pending);
        public Task<byte[]> DownloadCleanAsync(InstructorDocument document, CancellationToken ct = default) =>
            Task.FromResult(Verdict == DocumentScanVerdict.Clean ? Objects[document.BlobName] : throw new InvalidOperationException());
        public Task DeleteAsync(InstructorDocument document, CancellationToken ct = default)
        { Objects.Remove(document.BlobName); return Task.CompletedTask; }
    }
}
