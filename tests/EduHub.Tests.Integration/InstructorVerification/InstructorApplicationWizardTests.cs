using System.Net;
using System.Text.RegularExpressions;
using System.Collections.Concurrent;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Data.Storage;
using EduHub.Services.Email;
using MimeKit;
using EduHub.Tests.Integration.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.InstructorVerification;

public sealed class InstructorApplicationWizardTests
{
    private const string Page = "/InstructorApplication";
    private const string Legacy = "/Profile/ApplyToTeach";
    private static HttpClient Client(EduHubWebFactory factory) => factory.CreateClient(new WebApplicationFactoryClientOptions
    { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
    private static string Token(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
        Assert.True(match.Success);
        return WebUtility.HtmlDecode(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value);
    }
    private static async Task<HttpResponseMessage> Post(HttpClient client, string form, string target, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = Token(await client.GetStringAsync(form));
        return await client.PostAsync(target, new FormUrlEncodedContent(fields));
    }
    private static async Task<int> Student(EduHubWebFactory factory, HttpClient client)
    {
        var email = $"verification-{Guid.NewGuid():N}@eduhub.test";
        var id = await factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        await Login(client, email, EduHubWebFactory.TestPassword);
        return id;
    }
    private static async Task Login(HttpClient client, string email, string password) =>
        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, "/Account/Login", "/Account/Login", new() { ["Email"] = email, ["Password"] = password })).StatusCode);
    private static Task<InstructorApplication> Latest(EduHubWebFactory factory, int userId) => factory.QueryAsync(sp =>
        sp.GetRequiredService<ApplicationDbContext>().InstructorApplications.AsNoTracking().Where(a => a.ApplicantUserId == userId)
            .OrderByDescending(a => a.Revision).FirstAsync());
    private static Dictionary<string, string> Fields(InstructorApplication app) => new()
    { ["applicationId"] = app.Id.ToString(), ["version"] = Convert.ToBase64String(app.RowVersion) };
    private static async Task Save(HttpClient client, InstructorApplication app, int step, Dictionary<string, string> input)
    {
        var fields = Fields(app); fields["step"] = step.ToString();
        foreach (var (key, value) in input) fields[$"Input.{key}"] = value;
        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, $"{Page}?step={step}", $"{Page}/Save", fields)).StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Wizard_saves_drafts_and_submits_only_after_clean_evidence_and_declaration(bool smtpFails)
    {
        var storage = new FakeEvidence();
        var failingSender = smtpFails ? new ThrowingEmailSender() : null;
        using var factory = new EduHubWebFactory { InstructorVerificationEnabled = true, InstructorEvidenceStorage = storage,
            EmailSenderOverride = failingSender };
        using var client = Client(factory); var id = await Student(factory, client);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync(Legacy)).StatusCode);
        Assert.Contains("Start application", await client.GetStringAsync(Page));
        Assert.Equal(0, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorApplications.CountAsync()));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, Page, $"{Page}/Start", new() { ["applicationId"] = "0" })).StatusCode);
        var app = await Latest(factory, id);
        await Save(client, app, 1, new() { ["ProfessionalTitle"] = "Developer", ["Bio"] = new string('x', 220), ["Expertise"] = "C#", ["YearsOfExperience"] = "3" });
        app = await Latest(factory, id); Assert.Equal("Developer", app.ProfessionalTitle);
        await Save(client, app, 2, new() { ["Education"] = "Self-taught", ["ProfessionalExperience"] = "Projects", ["TeachingExperience"] = "None", ["TeachingLanguages"] = "English" });
        app = await Latest(factory, id);
        await Save(client, app, 3, new() { ["EvidenceUrl"] = "https://example.test/portfolio", ["TeachingDemoUrl"] = "https://example.test/demo" });
        app = await Latest(factory, id); Assert.Equal("Developer", app.ProfessionalTitle); Assert.Equal("English", app.TeachingLanguages);
        var fields = Fields(app); fields["acceptTerms"] = "true";
        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, $"{Page}?step=4", $"{Page}/Submit", fields)).StatusCode);
        Assert.Equal(InstructorApplicationStatus.Draft, (await Latest(factory, id)).Status);
        using var body = new MultipartFormDataContent();
        body.Add(new StringContent(Token(await client.GetStringAsync($"{Page}?step=3"))), "__RequestVerificationToken");
        body.Add(new StringContent(app.Id.ToString()), "applicationId"); body.Add(new StringContent("Resume"), "type");
        body.Add(new ByteArrayContent("%PDF-1.7\nTest fixture\n%%EOF"u8.ToArray()), "file", "resume.pdf");
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync($"{Page}/Upload", body)).StatusCode);
        var doc = await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorDocuments.AsNoTracking().SingleAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Page}/Download?documentId={doc.Id}")).StatusCode);
        storage.Verdict = DocumentScanVerdict.Clean;
        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, $"{Page}?step=3", $"{Page}/Refresh", new() { ["documentId"] = doc.Id.ToString() })).StatusCode);
        var download = await client.GetAsync($"{Page}/Download?documentId={doc.Id}");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode); Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        app = await Latest(factory, id);
        fields = Fields(app);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, $"{Page}?step=4", $"{Page}/Submit", fields)).StatusCode);
        Assert.Equal(InstructorApplicationStatus.Draft, (await Latest(factory, id)).Status);
        fields = Fields(app); fields["acceptTerms"] = "true";
        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, $"{Page}?step=4", $"{Page}/Submit", fields)).StatusCode);
        app = await Latest(factory, id); Assert.Equal(InstructorApplicationStatus.Submitted, app.Status);
        Assert.NotNull(app.TermsAcceptedAtUtc); Assert.Contains("read-only", await client.GetStringAsync(Page));
        await AssertLifecycleMessage(factory, id, "Instructor application received", failingSender);
        Assert.Contains("View Instructor Application", await client.GetStringAsync("/Notifications"));
        // A repeated submission must not produce duplicate notifications or emails.
        fields = Fields(app); fields["acceptTerms"] = "true";
        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, $"{Page}?step=4", $"{Page}/Submit", fields)).StatusCode);
        await AssertLifecycleMessage(factory, id, "Instructor application received", failingSender);
        Assert.Equal(0, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.CountAsync(p => p.InstructorProfileId == id)));
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Instructor/Dashboard")).StatusCode);
        Assert.Contains("Instructor application", await client.GetStringAsync("/Student/Dashboard"));
        Assert.DoesNotContain("Instructor workspace", await client.GetStringAsync("/Notifications"));
        using var denied = await Post(client, Page, "/Instructor/Courses/Create", new());
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Contains("AccessDenied", denied.Headers.Location?.ToString() ?? "");
        await Save(client, app, 1, new() { ["ProfessionalTitle"] = "Changed after submission" });
        Assert.Equal("Developer", (await Latest(factory, id)).ProfessionalTitle);
    }

    [Fact]
    public async Task Foreign_drafts_stale_versions_and_missing_antiforgery_cannot_modify_application()
    {
        using var factory = new EduHubWebFactory { InstructorVerificationEnabled = true };
        using var owner = Client(factory); using var other = Client(factory);
        var id = await Student(factory, owner); _ = await Student(factory, other);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync($"{Page}/Start", new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(owner, Page, $"{Page}/Start", new() { ["applicationId"] = "0" })).StatusCode);
        var initial = await Latest(factory, id);
        await Save(owner, initial, 1, new() { ["ProfessionalTitle"] = "Original" });
        await Save(owner, initial, 1, new() { ["ProfessionalTitle"] = "Stale" });
        var current = await Latest(factory, id); Assert.Equal("Original", current.ProfessionalTitle);
        var fields = Fields(current); fields["step"] = "1"; fields["Input.ProfessionalTitle"] = "Foreign";
        Assert.Equal(HttpStatusCode.NotFound, (await Post(other, Page, $"{Page}/Save", fields)).StatusCode);
        Assert.Equal("Original", (await Latest(factory, id)).ProfessionalTitle);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(owner, Page, $"{Page}/Start", new() { ["applicationId"] = "0" })).StatusCode);
        Assert.Equal(1, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorApplications.CountAsync(a => a.ApplicantUserId == id)));
    }

    [Fact]
    public async Task Enabled_wizard_blocks_legacy_submission_and_admin_decision()
    {
        using var factory = new EduHubWebFactory { InstructorVerificationEnabled = true };
        using var student = Client(factory); using var admin = Client(factory); var id = await Student(factory, student);
        await factory.RunAsync(async sp => { var db = sp.GetRequiredService<ApplicationDbContext>(); db.InstructorProfiles.Add(new InstructorProfile { InstructorProfileId = id, ApprovalStatus = InstructorApprovalStatus.Pending, AppliedAtUtc = DateTime.UtcNow }); await db.SaveChangesAsync(); });
        Assert.Equal(HttpStatusCode.Redirect, (await Post(student, Page, Legacy, new() { ["Bio"] = "Legacy bypass" })).StatusCode);
        await Login(admin, EduHubWebFactory.AdminEmail, EduHubWebFactory.AdminPassword);
        Assert.Contains("legacy pending application(s)", await admin.GetStringAsync("/Admin/InstructorApplications"));
        Assert.Equal(HttpStatusCode.Conflict, (await Post(admin, "/Admin/Dashboard", $"/Admin/InstructorApplications/Approve/{id}", new())).StatusCode);
        Assert.Equal(InstructorApprovalStatus.Pending, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.Where(p => p.InstructorProfileId == id).Select(p => p.ApprovalStatus).SingleAsync()));
        Assert.Contains("previous application", await student.GetStringAsync(Page));
    }

    [Fact]
    public async Task Returned_application_starts_new_revision_without_moving_old_evidence()
    {
        using var factory = new EduHubWebFactory { InstructorVerificationEnabled = true };
        using var client = Client(factory); var id = await Student(factory, client);
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var now = DateTime.UtcNow;
            var app = InstructorApplication.CreateDraft(id, 1, now);
            app.UpdateQualifications(new InstructorQualifications("Developer", new string('b', 220), "C#", 2,
                "Self-taught", "Projects", "None", "English", "https://example.test/portfolio", "https://example.test/demo"), now);
            db.InstructorApplications.Add(app); await db.SaveChangesAsync();
            var doc = InstructorDocument.Create(app, InstructorDocumentType.Resume, "cv.pdf", "application/pdf", 20, now);
            doc.RecordScanResult(true, now); db.InstructorDocuments.Add(doc); await db.SaveChangesAsync();
            app.AcceptTerms("v1", now); app.Submit(new[] { doc }, now); app.BeginReview(now);
            var admin = await db.ApplicationUsers.SingleAsync(u => u.Email == EduHubWebFactory.AdminEmail);
            db.InstructorReviews.Add(app.Decide(admin.Id, InstructorReviewDecision.RequestChanges,
                new InstructorEvaluation(10, 10, 10, 10, 10), false, "More evidence required", new[] { doc }, now));
            await db.SaveChangesAsync();
        });
        var previous = await Latest(factory, id);
        Assert.Contains("More evidence required", await client.GetStringAsync(Page));
        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, Page, $"{Page}/Start", Fields(previous))).StatusCode);
        var draft = await Latest(factory, id);
        Assert.Equal(2, draft.Revision); Assert.Equal(InstructorApplicationStatus.Draft, draft.Status);
        Assert.Equal("Developer", draft.ProfessionalTitle); Assert.Null(draft.TermsAcceptedAtUtc);
        Assert.Equal(InstructorApplicationStatus.Superseded, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorApplications.Where(a => a.Id == previous.Id).Select(a => a.Status).SingleAsync()));
        Assert.Equal(previous.Id, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorDocuments.Select(d => d.ApplicationId).SingleAsync()));
    }

    private const string AdminPage = "/Admin/InstructorApplications";

    private static async Task<InstructorApplication> Submitted(EduHubWebFactory factory, FakeEvidence storage, int id)
    {
        return await factory.QueryAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var now = DateTime.UtcNow;
            var app = InstructorApplication.CreateDraft(id, 1, now);
            app.UpdateQualifications(new InstructorQualifications("Developer", new string('b', 220), "C#", 3,
                "Self-taught", "Projects", "Mentoring", "English", "https://example.test/portfolio", "https://example.test/demo"), now);
            db.InstructorApplications.Add(app); await db.SaveChangesAsync();
            var bytes = "%PDF-1.7\nTest fixture\n%%EOF"u8.ToArray();
            var doc = InstructorDocument.Create(app, InstructorDocumentType.Resume, "cv.pdf", "application/pdf", bytes.Length, now);
            await storage.UploadAsync(doc, bytes); doc.RecordScanResult(true, now);
            db.InstructorDocuments.Add(doc); await db.SaveChangesAsync();
            app.AcceptTerms("v1", now); app.Submit(new[] { doc }, now); await db.SaveChangesAsync();
            return app;
        });
    }

    private static string ReviewUrl(int id) => $"{AdminPage}/Review/{id}";
    private static Dictionary<string, string> ReviewFields(InstructorApplication app, string decision = "Approve") => new()
    {
        ["version"] = Convert.ToBase64String(app.RowVersion), ["Decision"] = decision,
        ["Experience"] = "17", ["Qualifications"] = "12", ["Portfolio"] = "20", ["Teaching"] = "25", ["Completeness"] = "9",
        ["EvidenceVerified"] = "true", ["Reason"] = "Evidence assessed."
    };
    private static async Task<InstructorApplication> BeginReview(EduHubWebFactory factory, HttpClient admin, InstructorApplication app)
    {
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, ReviewUrl(app.Id), $"{AdminPage}/Begin/{app.Id}",
            new() { ["version"] = Convert.ToBase64String(app.RowVersion) })).StatusCode);
        var current = await Latest(factory, app.ApplicantUserId);
        Assert.Equal(InstructorApplicationStatus.UnderReview, current.Status);
        return current;
    }
    private static Task<string[]> RolesFor(EduHubWebFactory factory, int id) => factory.QueryAsync(async sp =>
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        return await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == id select r.Name!).ToArrayAsync();
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Admin_verification_approval_records_decision_and_swaps_role_atomically(bool smtpFails)
    {
        var storage = new FakeEvidence { Verdict = DocumentScanVerdict.Clean };
        var failingSender = smtpFails ? new ThrowingEmailSender() : null;
        using var factory = new EduHubWebFactory { InstructorVerificationEnabled = true, InstructorEvidenceStorage = storage,
            EmailSenderOverride = failingSender, EmailPublicBaseUrl = "https://eduhub.test" };
        using var student = Client(factory); using var admin = Client(factory);
        var id = await Student(factory, student); var app = await Submitted(factory, storage, id);
        await Login(admin, EduHubWebFactory.AdminEmail, EduHubWebFactory.AdminPassword);
        Assert.Contains("Developer", await admin.GetStringAsync(AdminPage));
        Assert.Contains("Professional experience", await admin.GetStringAsync(ReviewUrl(app.Id)));
        var doc = await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorDocuments.SingleAsync(d => d.ApplicationId == app.Id));
        using var file = await admin.GetAsync($"{AdminPage}/DownloadEvidence/{app.Id}?documentId={doc.Id}");
        Assert.Equal(HttpStatusCode.OK, file.StatusCode); Assert.Equal("attachment", file.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(HttpStatusCode.Redirect, (await student.GetAsync(ReviewUrl(app.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{AdminPage}/DownloadEvidence/{app.Id + 1000}?documentId={doc.Id}")).StatusCode);
        var stamp = await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().ApplicationUsers.Where(u => u.Id == id).Select(u => u.SecurityStamp).SingleAsync());
        app = await BeginReview(factory, admin, app);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, ReviewUrl(app.Id), $"{AdminPage}/Decide/{app.Id}", ReviewFields(app))).StatusCode);
        Assert.Equal(InstructorApplicationStatus.Approved, (await Latest(factory, id)).Status);
        Assert.Equal(new[] { RoleNames.Instructor }, await RolesFor(factory, id));
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var profile = await db.InstructorProfiles.SingleAsync(p => p.InstructorProfileId == id);
            Assert.Equal(InstructorApprovalStatus.Approved, profile.ApprovalStatus);
            Assert.Equal("Developer", profile.ProfessionalTitle); Assert.Null(profile.WebsiteUrl);
            Assert.True(await db.StudentProfiles.AnyAsync(p => p.StudentId == id));
            var decision = await db.InstructorReviews.SingleAsync(r => r.ApplicationId == app.Id);
            Assert.Equal(InstructorReviewDecision.Approve, decision.Decision);
            Assert.Equal(2, await db.Set<AdminAuditEntry>().CountAsync(a => a.Subject == $"InstructorApplication:{app.Id}"));
            Assert.NotEqual(stamp, await db.ApplicationUsers.Where(u => u.Id == id).Select(u => u.SecurityStamp).SingleAsync());
        });
        Assert.Contains("Evidence assessed.", await admin.GetStringAsync(ReviewUrl(app.Id)));
        // Approval rotates the old session. A new login must satisfy the same strict policy as a legacy instructor.
        var email = await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().ApplicationUsers
            .Where(u => u.Id == id).Select(u => u.Email!).SingleAsync());
        using var approved = Client(factory);
        await Login(approved, email, EduHubWebFactory.TestPassword);
        Assert.Equal(HttpStatusCode.OK, (await approved.GetAsync("/Instructor/Dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await approved.GetAsync("/Instructor/Courses/Create")).StatusCode);
        Assert.Contains("Approved", await approved.GetStringAsync(Page));
        await AssertLifecycleMessage(factory, id, "Instructor application approved", failingSender);
        Assert.Contains("View Instructor Application", await approved.GetStringAsync("/Notifications"));
    }

    [Theory]
    [InlineData("Reject", InstructorApplicationStatus.Rejected)]
    [InlineData("RequestChanges", InstructorApplicationStatus.ChangesRequired)]
    public async Task Admin_verification_nonapproval_preserves_student_and_reason(string decision, InstructorApplicationStatus expected)
    {
        var storage = new FakeEvidence { Verdict = DocumentScanVerdict.Clean };
        using var factory = new EduHubWebFactory { InstructorVerificationEnabled = true, InstructorEvidenceStorage = storage };
        using var student = Client(factory); using var admin = Client(factory);
        var id = await Student(factory, student); var app = await Submitted(factory, storage, id);
        await Login(admin, EduHubWebFactory.AdminEmail, EduHubWebFactory.AdminPassword);
        app = await BeginReview(factory, admin, app);
        var fields = ReviewFields(app, decision); fields["EvidenceVerified"] = "false"; fields["Teaching"] = "5";
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, ReviewUrl(app.Id), $"{AdminPage}/Decide/{app.Id}", fields)).StatusCode);
        Assert.Equal(expected, (await Latest(factory, id)).Status);
        Assert.Equal(new[] { RoleNames.Student }, await RolesFor(factory, id));
        Assert.Contains("Evidence assessed.", await student.GetStringAsync(Page));
        Assert.Equal(0, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.CountAsync(p => p.InstructorProfileId == id)));
        // Replaying a decision with a stale version must never create a second record.
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, "/Admin/Dashboard", $"{AdminPage}/Decide/{app.Id}", ReviewFields(app))).StatusCode);
        Assert.Equal(1, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorReviews.CountAsync(r => r.ApplicationId == app.Id)));
        await AssertLifecycleMessage(factory, id, decision == "Reject" ? "Instructor application decision" : "Instructor application needs changes");
    }

    [Fact]
    public async Task Admin_verification_blocks_low_scores_stale_versions_and_unclean_evidence()
    {
        var storage = new FakeEvidence { Verdict = DocumentScanVerdict.Clean };
        using var factory = new EduHubWebFactory { InstructorVerificationEnabled = true, InstructorEvidenceStorage = storage };
        using var student = Client(factory); using var admin = Client(factory);
        var id = await Student(factory, student); var submitted = await Submitted(factory, storage, id);
        await Login(admin, EduHubWebFactory.AdminEmail, EduHubWebFactory.AdminPassword);
        var app = await BeginReview(factory, admin, submitted);
        var fields = ReviewFields(app); fields["Teaching"] = "5";
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, ReviewUrl(app.Id), $"{AdminPage}/Decide/{app.Id}", fields)).StatusCode);
        fields = ReviewFields(app); fields["EvidenceVerified"] = "false";
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, ReviewUrl(app.Id), $"{AdminPage}/Decide/{app.Id}", fields)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, ReviewUrl(app.Id), $"{AdminPage}/Decide/{app.Id}", ReviewFields(submitted))).StatusCode);
        storage.Verdict = DocumentScanVerdict.Rejected;
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, ReviewUrl(app.Id), $"{AdminPage}/Decide/{app.Id}", ReviewFields(app))).StatusCode);
        Assert.Equal(InstructorApplicationStatus.UnderReview, (await Latest(factory, id)).Status);
        Assert.Equal(new[] { RoleNames.Student }, await RolesFor(factory, id));
        Assert.Equal(0, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorReviews.CountAsync(r => r.ApplicationId == app.Id)));
        await AssertNoLifecycleMessage(factory, id);
    }

    [Fact]
    public async Task Admin_verification_hides_drafts_and_requires_antiforgery()
    {
        using var factory = new EduHubWebFactory { InstructorVerificationEnabled = true };
        using var student = Client(factory); using var admin = Client(factory);
        var id = await Student(factory, student);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(student, Page, $"{Page}/Start", new() { ["applicationId"] = "0" })).StatusCode);
        var draft = await Latest(factory, id);
        await Login(admin, EduHubWebFactory.AdminEmail, EduHubWebFactory.AdminPassword);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(ReviewUrl(draft.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post(admin, "/Admin/Dashboard", $"{AdminPage}/Begin/{draft.Id}", new() { ["version"] = Convert.ToBase64String(draft.RowVersion) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"{AdminPage}/Begin/{draft.Id}", new FormUrlEncodedContent(new Dictionary<string, string>()))).StatusCode);
        Assert.Equal(InstructorApplicationStatus.Draft, (await Latest(factory, id)).Status);
    }

    [Fact]
    public async Task Admin_verification_rolls_back_if_instructor_role_assignment_fails()
    {
        var storage = new FakeEvidence { Verdict = DocumentScanVerdict.Clean };
        using var factory = new EduHubWebFactory { InstructorVerificationEnabled = true, InstructorEvidenceStorage = storage };
        using var student = Client(factory); using var admin = Client(factory);
        var id = await Student(factory, student); var app = await Submitted(factory, storage, id);
        await Login(admin, EduHubWebFactory.AdminEmail, EduHubWebFactory.AdminPassword);
        app = await BeginReview(factory, admin, app);
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            db.Roles.Remove(await db.Roles.SingleAsync(r => r.Name == RoleNames.Instructor));
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, ReviewUrl(app.Id), $"{AdminPage}/Decide/{app.Id}", ReviewFields(app))).StatusCode);
        Assert.Equal(InstructorApplicationStatus.UnderReview, (await Latest(factory, id)).Status);
        Assert.Equal(new[] { RoleNames.Student }, await RolesFor(factory, id));
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.InstructorProfiles.AnyAsync(p => p.InstructorProfileId == id));
            Assert.False(await db.InstructorReviews.AnyAsync(r => r.ApplicationId == app.Id));
            Assert.Equal(1, await db.Set<AdminAuditEntry>().CountAsync(a => a.Subject == $"InstructorApplication:{app.Id}"));
        });
        await AssertNoLifecycleMessage(factory, id);
    }

    [Fact]
    public async Task Concurrent_admin_decisions_commit_only_one_review_and_notification()
    {
        var storage = new FakeEvidence { Verdict = DocumentScanVerdict.Clean };
        using var factory = new EduHubWebFactory { InstructorVerificationEnabled = true, InstructorEvidenceStorage = storage };
        using var student = Client(factory); using var admin = Client(factory); using var second = Client(factory);
        var id = await Student(factory, student); var app = await Submitted(factory, storage, id);
        await Login(admin, EduHubWebFactory.AdminEmail, EduHubWebFactory.AdminPassword);
        var secondEmail = $"reviewer-{Guid.NewGuid():N}@eduhub.test";
        await factory.CreateUserAsync(secondEmail, RoleNames.Admin, confirmed: true);
        await Login(second, secondEmail, EduHubWebFactory.TestPassword);
        app = await BeginReview(factory, admin, app);
        var approve = ReviewFields(app); var reject = ReviewFields(app, "Reject");
        approve["__RequestVerificationToken"] = Token(await admin.GetStringAsync(ReviewUrl(app.Id)));
        reject["__RequestVerificationToken"] = Token(await second.GetStringAsync(ReviewUrl(app.Id)));
        var responses = await Task.WhenAll(admin.PostAsync($"{AdminPage}/Decide/{app.Id}", new FormUrlEncodedContent(approve)),
            second.PostAsync($"{AdminPage}/Decide/{app.Id}", new FormUrlEncodedContent(reject)));
        foreach (var response in responses) { using (response) Assert.Equal(HttpStatusCode.Redirect, response.StatusCode); }
        var current = await Latest(factory, id);
        Assert.Contains(current.Status, new[] { InstructorApplicationStatus.Approved, InstructorApplicationStatus.Rejected });
        Assert.Equal(new[] { current.Status == InstructorApplicationStatus.Approved ? RoleNames.Instructor : RoleNames.Student }, await RolesFor(factory, id));
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(1, await db.InstructorReviews.CountAsync(r => r.ApplicationId == app.Id));
            Assert.Equal(2, await db.Set<AdminAuditEntry>().CountAsync(a => a.Subject == $"InstructorApplication:{app.Id}"));
            Assert.Equal(1, await db.Notifications.CountAsync(n => n.UserId == id && n.LinkUrl == Page));
        });
        await AssertLifecycleMessage(factory, id, current.Status == InstructorApplicationStatus.Approved ? "Instructor application approved" : "Instructor application decision");
    }

    private static async Task AssertLifecycleMessage(EduHubWebFactory factory, int id, string subject,
        ThrowingEmailSender? failingSender = null)
    {
        var notifications = await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Notifications
            .AsNoTracking().Where(n => n.UserId == id && n.LinkUrl == Page).ToListAsync());
        var notification = Assert.Single(notifications);
        Assert.Equal(subject, notification.Title);
        Assert.Equal(NotificationType.Approval, notification.Type);
        Assert.Null(notification.ReadAtUtc);
        Assert.DoesNotContain("Evidence assessed.", notification.Body);
        // Fixtures create confirmed users directly; no registration mail is expected.
        var files = MailFiles(factory);
        if (failingSender is not null)
        {
            Assert.Equal(1, failingSender.Attempts);
            Assert.Empty(files);
            return;
        }
        var path = Assert.Single(files);
        using var stream = File.OpenRead(path);
        var mime = MimeMessage.Load(stream);
        Assert.Equal(subject, mime.Subject);
        Assert.IsType<MultipartAlternative>(mime.Body);
        var html = Assert.IsType<string>(mime.HtmlBody);
        var text = Assert.IsType<string>(mime.TextBody);
        var email = await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().ApplicationUsers
            .Where(u => u.Id == id).Select(u => u.Email).SingleAsync());
        Assert.Equal(email, Assert.Single(mime.To.Mailboxes).Address);
        Assert.DoesNotContain("Evidence assessed.", html);
        Assert.DoesNotContain("Evidence assessed.", text);
        Assert.DoesNotContain("example.test/", html);
        Assert.DoesNotContain("example.test/", text);
        if (factory.EmailPublicBaseUrl.Length > 0)
        {
            Assert.Contains("https://eduhub.test/InstructorApplication", html);
            Assert.Contains("https://eduhub.test/InstructorApplication", text);
        }
        else
        {
            Assert.DoesNotContain("href=", html);
            Assert.Contains("Sign in to EduHub", text);
        }
    }

    private static string[] MailFiles(EduHubWebFactory factory) => Directory.Exists(factory.MailDirectory)
        ? Directory.GetFiles(factory.MailDirectory, "*.eml") : [];

    private static async Task AssertNoLifecycleMessage(EduHubWebFactory factory, int id)
    {
        Assert.Equal(0, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Notifications
            .CountAsync(n => n.UserId == id && n.LinkUrl == Page)));
        Assert.Empty(MailFiles(factory));
    }

    private sealed class ThrowingEmailSender : IEmailSender
    {
        public int Attempts { get; private set; }
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Attempts++;
            throw new IOException("Simulated mail provider outage.");
        }
    }

    private sealed class FakeEvidence : IInstructorDocumentStorage
    {
        public bool ScanConfigured => true;
        private readonly ConcurrentDictionary<string, byte[]> _files = new();
        public DocumentScanVerdict Verdict { get; set; }
        public Task UploadAsync(InstructorDocument document, byte[] content, CancellationToken ct = default) { _files[document.BlobName] = content; return Task.CompletedTask; }
        public Task<DocumentScanVerdict> GetScanVerdictAsync(InstructorDocument document, CancellationToken ct = default) => Task.FromResult(_files.ContainsKey(document.BlobName) ? Verdict : DocumentScanVerdict.Pending);
        public Task<byte[]> DownloadCleanAsync(InstructorDocument document, CancellationToken ct = default) => Task.FromResult(_files[document.BlobName]);
        public Task DeleteAsync(InstructorDocument document, CancellationToken ct = default) { _files.TryRemove(document.BlobName, out _); return Task.CompletedTask; }
    }
}
