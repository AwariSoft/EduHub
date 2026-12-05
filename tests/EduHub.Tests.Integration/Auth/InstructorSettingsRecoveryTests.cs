using System.Net;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Auth;

public class InstructorSettingsRecoveryTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
{
    private readonly EduHubWebFactory _factory = factory;
    private static readonly Uri Origin = new("https://localhost");
    private const string LoginPath = "/Account/Login";

    private sealed record Account(int Id, string Email);

    private HttpClient NewClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = Origin,
        AllowAutoRedirect = false
    });

    private static async Task<string> AntiforgeryTokenAsync(HttpClient client, string formPath)
    {
        var html = await client.GetStringAsync(formPath);
        var match = Regex.Match(html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
        Assert.True(match.Success, $"Antiforgery token not found on {formPath}");
        return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
    }

    private async Task<HttpClient> SignInAsync(Account account)
    {
        var client = NewClient();
        var token = await AntiforgeryTokenAsync(client, LoginPath);
        var login = await client.PostAsync(LoginPath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = account.Email,
            ["Password"] = EduHubWebFactory.TestPassword,
            ["RememberMe"] = "false",
            ["ReturnUrl"] = string.Empty,
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    private async Task<Account> CreateInstructorAsync(InstructorApprovalStatus status)
    {
        var email = $"curr-{Guid.NewGuid():N}@eduhub.test";
        var id = await _factory.CreateUserAsync(email, RoleNames.Instructor, confirmed: true);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            db.InstructorProfiles.Add(new InstructorProfile
            {
                InstructorProfileId = id,
                ApprovalStatus = status,
                AppliedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });
        return new Account(id, email);
    }

    private const string Settings = "/Instructor/Settings";

    private async Task<HttpResponseMessage> SaveAsync(HttpClient client, string name, bool enrollment, bool approval, bool platform)
    {
        var token = await AntiforgeryTokenAsync(client, Settings);
        return await client.PostAsync(Settings, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["DisplayName"] = name,
            ["Email"] = "forged@example.test", ["EnrollmentEmails"] = enrollment ? "true" : "false",
            ["ApprovalEmails"] = approval ? "true" : "false", ["PlatformEmails"] = platform ? "true" : "false"
        }));
    }

    [Fact]
    public async Task DefaultsAndSettingsPersistWithoutChangingEmailOrAnotherAccount()
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var other = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client = await SignInAsync(account);
        var initial = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.SingleAsync(p => p.InstructorProfileId == account.Id));
        Assert.True(initial.EnrollmentEmails);
        Assert.True(initial.ApprovalEmails);
        Assert.False(initial.PlatformEmails);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Settings)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await SaveAsync(client, "Updated Teacher", false, false, true)).StatusCode);
        var saved = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.Include(p => p.User).SingleAsync(p => p.InstructorProfileId == account.Id));
        Assert.Equal("Updated Teacher", saved.User.DisplayName);
        Assert.Equal(account.Email, saved.User.Email);
        Assert.False(saved.EnrollmentEmails);
        Assert.False(saved.ApprovalEmails);
        Assert.True(saved.PlatformEmails);
        var untouched = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.SingleAsync(p => p.InstructorProfileId == other.Id));
        Assert.True(untouched.EnrollmentEmails);
        Assert.True(untouched.ApprovalEmails);
        Assert.False(untouched.PlatformEmails);
        Assert.Contains("Updated Teacher", await client.GetStringAsync(Settings));
    }

    [Fact]
    public async Task InvalidNameDoesNotChangePreferences()
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client = await SignInAsync(account);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(client, new string('x', 201), false, false, true)).StatusCode);
        var saved = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.SingleAsync(p => p.InstructorProfileId == account.Id));
        Assert.True(saved.EnrollmentEmails);
        Assert.True(saved.ApprovalEmails);
        Assert.False(saved.PlatformEmails);
    }

    [Fact]
    public async Task AnonymousAndStudentCannotAccessSettings()
    {
        using var anonymous = NewClient();
        Assert.Equal(HttpStatusCode.Redirect, (await anonymous.GetAsync(Settings)).StatusCode);
        var email = $"settings-student-{Guid.NewGuid():N}@eduhub.test";
        var id = await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        using var student = await SignInAsync(new Account(id, email));
        Assert.Contains((await student.GetAsync(Settings)).StatusCode, new[] { HttpStatusCode.Redirect, HttpStatusCode.Forbidden });
    }

    [Fact]
    public async Task MissingAntiforgeryTokenCannotSaveSettings()
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client = await SignInAsync(account);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(Settings, new FormUrlEncodedContent(new Dictionary<string, string> { ["DisplayName"] = "Test" }))).StatusCode);
    }
    [Fact]
    public async Task PublicAndWorkspaceHeadersShareAccountMenuWithoutDuplicateWorkspaceLinks()
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client = await SignInAsync(account);
        foreach (var path in new[] { "/", "/courses", "/learning-paths" })
        {
            using var response = await client.GetAsync(path);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"GET {path}: expected 200, received {(int)response.StatusCode} ({response.StatusCode}).");
            var html = await response.Content.ReadAsStringAsync();
            Assert.Contains("aria-label=\"Account menu\"", html);
            Assert.Contains("My Workspace", html);
            Assert.Contains("aria-label=\"Notifications\"", html);
            Assert.Contains("href=\"/Notifications\"", html);
            Assert.DoesNotContain(">Workspace</a>", html);
            Assert.DoesNotContain(">My workspace</a>", html);
        }
        var workspace = await client.GetStringAsync(Settings);
        Assert.Contains("aria-label=\"Account menu\"", workspace);
        Assert.Contains("Public website", workspace);
        Assert.DoesNotContain("My Workspace", workspace);
    }

    [Fact]
    public async Task PasswordChangeFromSettingsReturnsToSettings()
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client = await SignInAsync(account);
        const string path = "/Account/ChangePassword?fromInstructorSettings=true";
        Assert.Contains("Back to settings", await client.GetStringAsync(path));
        var next = $"Next-{Guid.NewGuid():N}!9";
        using var response = await client.PostAsync("/Account/ChangePassword", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, path),
            ["CurrentPassword"] = EduHubWebFactory.TestPassword, ["NewPassword"] = next,
            ["ConfirmPassword"] = next, ["FromInstructorSettings"] = "true"
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Instructor/Settings", response.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Your password has been changed.", await client.GetStringAsync(Settings));
    }

    [Fact]
    public async Task AccountClosureRequiresConsentAndPasswordAndInvalidatesOtherSession()
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client = await SignInAsync(account);
        using var otherSession = await SignInAsync(account);
        const string path = "/Instructor/Settings/CloseAccount";
        async Task<HttpResponseMessage> Close(string password, bool confirmed) => await client.PostAsync(path,
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, Settings),
                ["currentPassword"] = password, ["confirmClosure"] = confirmed ? "true" : "false"
            }));
        using var missingToken = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
        using var noConsent = await Close(EduHubWebFactory.TestPassword, false);
        using var wrongPassword = await Close("wrong-password", true);
        Assert.Equal(HttpStatusCode.Redirect, noConsent.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, wrongPassword.StatusCode);
        Assert.True(await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().ApplicationUsers.Where(u => u.Id == account.Id).Select(u => u.IsActive).SingleAsync()));
        using var closed = await Close(EduHubWebFactory.TestPassword, true);
        Assert.Equal(HttpStatusCode.Redirect, closed.StatusCode);
        Assert.False(await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().ApplicationUsers.Where(u => u.Id == account.Id).Select(u => u.IsActive).SingleAsync()));
        Assert.True(await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.AnyAsync(p => p.InstructorProfileId == account.Id)));
        Assert.Equal(HttpStatusCode.Redirect, (await otherSession.GetAsync(Settings)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync(Settings)).StatusCode);
    }

    [Fact]
    public async Task AccountWithEvenSoftDeletedCourseRequiresManagedClosure()
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var tag = Guid.NewGuid().ToString("N")[..12];
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var category = new Category { Name = "Closure " + tag, Slug = "closure-" + tag };
            db.Categories.Add(category);
            await db.SaveChangesAsync();
            db.Courses.Add(new Course { InstructorProfileId = account.Id, CategoryId = category.CategoryId,
                Code = "C" + tag, Slug = "closure-course-" + tag, Title = "Closure course", Description = "Test course",
                IsDeleted = true, CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        using var client = await SignInAsync(account);
        using var response = await client.PostAsync("/Instructor/Settings/CloseAccount", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, Settings),
            ["currentPassword"] = EduHubWebFactory.TestPassword, ["confirmClosure"] = "true"
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().ApplicationUsers.Where(u => u.Id == account.Id).Select(u => u.IsActive).SingleAsync()));
        Assert.Contains("managed closure", await client.GetStringAsync(Settings));
    }
}
