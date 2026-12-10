using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Tests.Integration.Commerce;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Tests.Integration.InstructorVerification;

public sealed class InstructorVerificationPersistenceTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly InstructorEvaluation Passing = new(20, 10, 20, 25, 10);
    private static readonly InstructorQualifications Complete = new("Developer", new string('a', 200), "C#", 3,
        "Self-taught", "Portfolio projects", "No formal teaching", "English", "https://example.test/portfolio", "https://example.test/demo");

    private static async Task<int> AddUserAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser { UserName = $"{Guid.NewGuid():N}@example.test", DisplayName = "Test user", EmailConfirmed = true, CreatedAtUtc = Now };
        db.ApplicationUsers.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private static async Task<InstructorApplication> DraftAsync(ApplicationDbContext db, int userId)
    {
        var app = InstructorApplication.CreateDraft(userId, 1, Now);
        app.UpdateQualifications(Complete, Now);
        app.AcceptTerms("v1", Now);
        db.InstructorApplications.Add(app);
        await db.SaveChangesAsync();
        return app;
    }

    private static async Task<InstructorDocument> ResumeAsync(ApplicationDbContext db, InstructorApplication app, bool clean = true)
    {
        var doc = InstructorDocument.Create(app, InstructorDocumentType.Resume, "resume.pdf", "application/pdf", 1024, Now);
        if (clean) doc.RecordScanResult(true, Now);
        db.InstructorDocuments.Add(doc);
        await db.SaveChangesAsync();
        return doc;
    }

    [Fact]
    public async Task Additive_migration_preserves_existing_profiles_and_roles()
    {
        using var scratch = new ScratchDatabase();
        scratch.MigrateTo("20261202044635_AddAdministration");
        int approvedId, pendingId, rejectedId;
        await using (var db = scratch.CreateContext())
        {
            approvedId = await AddUserAsync(db); pendingId = await AddUserAsync(db); rejectedId = await AddUserAsync(db);
            var instructor = new IdentityRole<int> { Name = "Instructor", NormalizedName = "INSTRUCTOR" };
            var student = new IdentityRole<int> { Name = "Student", NormalizedName = "STUDENT" };
            db.Roles.AddRange(instructor, student);
            await db.SaveChangesAsync();
            db.UserRoles.AddRange(new IdentityUserRole<int> { UserId = approvedId, RoleId = instructor.Id },
                new IdentityUserRole<int> { UserId = pendingId, RoleId = student.Id }, new IdentityUserRole<int> { UserId = rejectedId, RoleId = student.Id });
            db.InstructorProfiles.AddRange(new InstructorProfile { InstructorProfileId = approvedId, ApprovalStatus = InstructorApprovalStatus.Approved, AppliedAtUtc = Now, DecidedAtUtc = Now },
                new InstructorProfile { InstructorProfileId = pendingId, ApprovalStatus = InstructorApprovalStatus.Pending, AppliedAtUtc = Now },
                new InstructorProfile { InstructorProfileId = rejectedId, ApprovalStatus = InstructorApprovalStatus.Rejected, AppliedAtUtc = Now, DecidedAtUtc = Now });
            await db.SaveChangesAsync();
        }
        scratch.MigrateTo();
        await using var after = scratch.CreateContext();
        Assert.Equal(InstructorApprovalStatus.Approved, (await after.InstructorProfiles.SingleAsync(x => x.InstructorProfileId == approvedId)).ApprovalStatus);
        Assert.Equal(InstructorApprovalStatus.Pending, (await after.InstructorProfiles.SingleAsync(x => x.InstructorProfileId == pendingId)).ApprovalStatus);
        Assert.Equal(InstructorApprovalStatus.Rejected, (await after.InstructorProfiles.SingleAsync(x => x.InstructorProfileId == rejectedId)).ApprovalStatus);
        Assert.Equal("Instructor", await (from r in after.Roles join ur in after.UserRoles on r.Id equals ur.RoleId where ur.UserId == approvedId select r.Name).SingleAsync());
        Assert.Equal(3, await after.UserRoles.CountAsync());
        Assert.Empty(await after.InstructorApplications.ToListAsync()); // no fabricated verified applications
    }

    [Fact]
    public async Task Submit_requires_persisted_clean_cv_and_locks_qualifications()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var app = await DraftAsync(db, await AddUserAsync(db));
        var doc = await ResumeAsync(db, app, clean: false);
        Assert.Throws<InvalidOperationException>(() => app.Submit([doc], Now));
        Assert.Throws<InvalidOperationException>(() => app.Submit([], Now));
        doc.RecordScanResult(true, Now);
        await db.SaveChangesAsync();
        app.Submit([doc], Now);
        Assert.Throws<InvalidOperationException>(() => app.UpdateQualifications(Complete, Now));
        Assert.Throws<InvalidOperationException>(() => InstructorDocument.Create(app, InstructorDocumentType.Certificate, "cert.pdf", "application/pdf", 1024, Now));
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Assert.Equal(InstructorApplicationStatus.Submitted, (await db.InstructorApplications.SingleAsync()).Status);
    }

    [Fact]
    public async Task Request_changes_preserves_review_and_creates_distinct_draft()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var app = await DraftAsync(db, await AddUserAsync(db)); var reviewer = await AddUserAsync(db);
        var doc = await ResumeAsync(db, app);
        app.Submit([doc], Now); app.BeginReview(Now);
        db.InstructorReviews.Add(app.Decide(reviewer, InstructorReviewDecision.RequestChanges, Passing, false, "Provide a clearer demo", [doc], Now));
        await db.SaveChangesAsync();
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            var next = app.CreateNextRevision(Now);
            await db.SaveChangesAsync(); // release active index slot before insert
            db.InstructorApplications.Add(next); await db.SaveChangesAsync();
            await tx.CommitAsync();
            Assert.Null(next.TermsVersion); Assert.Equal(2, next.Revision);
        }
        db.ChangeTracker.Clear();
        var revisions = await db.InstructorApplications.OrderBy(x => x.Revision).ToListAsync();
        Assert.Equal(InstructorApplicationStatus.Superseded, revisions[0].Status);
        Assert.Equal(InstructorApplicationStatus.Draft, revisions[1].Status);
        Assert.Equal(revisions[0].Id, (await db.InstructorDocuments.SingleAsync()).ApplicationId);
        Assert.Equal("Provide a clearer demo", (await db.InstructorReviews.SingleAsync()).Reason);
    }

    [Fact]
    public async Task Approval_requires_verified_evidence_and_pass_marks_and_cannot_repeat()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var app = await DraftAsync(db, await AddUserAsync(db)); var reviewer = await AddUserAsync(db);
        var doc = await ResumeAsync(db, app);
        app.Submit([doc], Now); app.BeginReview(Now);
        Assert.Throws<ArgumentException>(() => app.Decide(app.ApplicantUserId, InstructorReviewDecision.Approve, Passing, true, "Self review", [doc], Now));
        Assert.Throws<InvalidOperationException>(() => app.Decide(reviewer, InstructorReviewDecision.Approve, Passing, false, "Not verified", [doc], Now));
        Assert.Throws<InvalidOperationException>(() => app.Decide(reviewer, InstructorReviewDecision.Approve, new(20,15,25,19,10), true, "Low teaching score", [doc], Now));
        db.InstructorReviews.Add(app.Decide(reviewer, InstructorReviewDecision.Approve, Passing, true, "Verified", [doc], Now));
        await db.SaveChangesAsync();
        Assert.Throws<InvalidOperationException>(() => app.Decide(reviewer, InstructorReviewDecision.Reject, Passing, true, "Repeated decision", [doc], Now));
        Assert.Equal(InstructorApplicationStatus.Approved, app.Status);
        Assert.Single(await db.InstructorReviews.ToListAsync());
    }

    [Fact]
    public async Task Unique_active_application_index_rejects_duplicate_drafts()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var db = scratch.CreateContext();
        var userId = await AddUserAsync(db); await DraftAsync(db, userId);
        db.InstructorApplications.Add(InstructorApplication.CreateDraft(userId, 2, Now));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Rowversion_rejects_concurrent_draft_edits()
    {
        using var scratch = new ScratchDatabase(); scratch.MigrateTo();
        await using var first = scratch.CreateContext();
        var app = await DraftAsync(first, await AddUserAsync(first));
        await using var second = scratch.CreateContext();
        var stale = await second.InstructorApplications.SingleAsync(x => x.Id == app.Id);
        app.UpdateQualifications(Complete with { ProfessionalTitle = "First" }, Now.AddMinutes(1));
        await first.SaveChangesAsync();
        stale.UpdateQualifications(Complete with { ProfessionalTitle = "Second" }, Now.AddMinutes(2));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }
}
