using System.Net;
using System.Security.Claims;
using EduHub.Services.Authorization;
using Microsoft.AspNetCore.Authorization;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Auth;

public class AuthFlowTests : IClassFixture<EduHubWebFactory>
{
    private static readonly Uri Origin = new("https://localhost");
    private const string GenericLoginError = "Invalid email or password.";
    private readonly EduHubWebFactory _factory;

    public AuthFlowTests(EduHubWebFactory factory) => _factory = factory;

    // Each client has its own cookie container. The https base address lets Secure cookies flow.
    private HttpClient NewClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = Origin,
        AllowAutoRedirect = false
    });

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@eduhub.test";

    private static string? Location(HttpResponseMessage response) => response.Headers.Location?.ToString();

    private static async Task<string> AntiforgeryTokenAsync(HttpClient client, string formPath)
    {
        var html = await client.GetStringAsync(formPath);
        var match = Regex.Match(html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
        Assert.True(match.Success, $"Antiforgery token not found on {formPath}");
        return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
    }

    private static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string formPath, string postPath, IDictionary<string, string> fields, bool includeToken = true)
    {
        var body = new Dictionary<string, string>(fields);
        if (includeToken)
        {
            body["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, formPath);
        }

        return await client.PostAsync(postPath, new FormUrlEncodedContent(body));
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password, string? returnUrl = null) =>
        PostFormAsync(client, "/Account/Login", "/Account/Login", new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["RememberMe"] = "false",
            ["ReturnUrl"] = returnUrl ?? string.Empty
        });

    private static bool IsRedirectToLogin(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.Redirect && Location(response)!.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase);

    private static bool IsAccessDenied(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.Forbidden ||
        (response.StatusCode == HttpStatusCode.Redirect && Location(response)!.Contains("AccessDenied", StringComparison.OrdinalIgnoreCase));

    [Theory]
    [InlineData("/Student/Dashboard")]
    [InlineData("/Instructor/Dashboard")]
    [InlineData("/Admin/Dashboard")]
    [InlineData("/Profile")]
    public async Task Anonymous_user_is_redirected_to_login_from_protected_routes(string path)
    {
        using var client = NewClient();

        var response = await client.GetAsync(path);

        Assert.True(IsRedirectToLogin(response), $"Expected redirect to login, got {(int)response.StatusCode} {Location(response)}");
    }

    [Fact]
    public async Task Register_creates_unconfirmed_student_and_ignores_injected_role_and_status()
    {
        using var client = NewClient();
        var email = UniqueEmail();

        await PostFormAsync(client, "/Account/Register", "/Account/Register", new Dictionary<string, string>
        {
            ["DisplayName"] = "New Student",
            ["Email"] = email,
            ["Password"] = EduHubWebFactory.TestPassword,
            ["ConfirmPassword"] = EduHubWebFactory.TestPassword,
            // Overposting attempt: none of these may be bound.
            ["Role"] = RoleNames.Admin,
            ["Roles"] = RoleNames.Admin,
            ["IsActive"] = "false",
            ["EmailConfirmed"] = "true",
            ["Id"] = "1"
        });

        var state = await _factory.GetStateAsync(email);
        Assert.Equal(new[] { RoleNames.Student }, state.Roles);
        Assert.True(state.IsActive);
        Assert.False(state.EmailConfirmed);
    }

    [Fact]
    public async Task Valid_login_for_confirmed_student_redirects_to_student_dashboard()
    {
        var email = UniqueEmail();
        await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        using var client = NewClient();

        var login = await LoginAsync(client, email, EduHubWebFactory.TestPassword);
        var dashboard = await client.GetAsync("/Student/Dashboard");

        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Contains("/Student", Location(login));
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_shows_generic_error()
    {
        var email = UniqueEmail();
        await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        using var client = NewClient();

        var response = await LoginAsync(client, email, "Wrong-password-123!");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(GenericLoginError, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unknown_email_shows_the_same_generic_error_as_wrong_password()
    {
        using var client = NewClient();

        var response = await LoginAsync(client, UniqueEmail(), "Wrong-password-123!");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(GenericLoginError, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unconfirmed_account_cannot_log_in()
    {
        var email = UniqueEmail();
        await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: false);
        using var client = NewClient();

        var login = await LoginAsync(client, email, EduHubWebFactory.TestPassword);
        var dashboard = await client.GetAsync("/Student/Dashboard");

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(IsRedirectToLogin(dashboard));
    }

    [Fact]
    public async Task Deactivated_account_cannot_log_in()
    {
        var email = UniqueEmail();
        await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        await _factory.SetActiveAsync(email, active: false);
        using var client = NewClient();

        var login = await LoginAsync(client, email, EduHubWebFactory.TestPassword);
        var dashboard = await client.GetAsync("/Student/Dashboard");

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(IsRedirectToLogin(dashboard));
    }

    [Fact]
    public async Task Account_is_locked_out_after_repeated_failures_even_with_correct_password()
    {
        var email = UniqueEmail();
        await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        using var client = NewClient();

        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(client, email, "Wrong-password-123!");
        }

        var locked = await LoginAsync(client, email, EduHubWebFactory.TestPassword);

        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.Null(Location(locked));
        Assert.True(IsRedirectToLogin(await client.GetAsync("/Student/Dashboard")));
    }

    [Fact]
    public async Task Logout_requires_antiforgery_token_and_ends_the_session()
    {
        var email = UniqueEmail();
        await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        using var client = NewClient();
        await LoginAsync(client, email, EduHubWebFactory.TestPassword);

        var withoutToken = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));
        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Student/Dashboard")).StatusCode);

        var logout = await PostFormAsync(client, "/Account/Login", "/Account/Logout", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.True(IsRedirectToLogin(await client.GetAsync("/Student/Dashboard")));
    }

    [Fact]
    public async Task Student_cannot_access_instructor_or_admin_areas()
    {
        var email = UniqueEmail();
        await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        using var client = NewClient();
        await LoginAsync(client, email, EduHubWebFactory.TestPassword);

        var instructor = await client.GetAsync("/Instructor/Dashboard");
        var admin = await client.GetAsync("/Admin/Dashboard");

        Assert.True(IsAccessDenied(instructor), $"Instructor area returned {(int)instructor.StatusCode}");
        Assert.True(IsAccessDenied(admin), $"Admin area returned {(int)admin.StatusCode}");
    }

    [Fact]
    public async Task Instructor_cannot_access_admin_area_but_can_access_instructor_area()
    {
        var email = UniqueEmail();
        var id = await _factory.CreateUserAsync(email, RoleNames.Instructor, confirmed: true);
        // The Instructor role is only granted together with an approved profile (see Policies.InstructorOnly).
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            db.InstructorProfiles.Add(new InstructorProfile
            {
                InstructorProfileId = id,
                ApprovalStatus = InstructorApprovalStatus.Approved,
                AppliedAtUtc = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        });
        using var client = NewClient();
        await LoginAsync(client, email, EduHubWebFactory.TestPassword);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Instructor/Dashboard")).StatusCode);
        Assert.True(IsAccessDenied(await client.GetAsync("/Admin/Dashboard")));
    }

    [Fact]
    public async Task Instructor_without_approved_profile_is_denied_not_error()
    {
        var email = UniqueEmail();
        await _factory.CreateUserAsync(email, RoleNames.Instructor, confirmed: true);
        using var client = NewClient();
        await LoginAsync(client, email, EduHubWebFactory.TestPassword);

        Assert.True(IsAccessDenied(await client.GetAsync("/Instructor/Dashboard")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(InstructorApprovalStatus.Pending)]
    [InlineData(InstructorApprovalStatus.Rejected)]
    public async Task Instructor_role_alone_cannot_access_any_teaching_controller(InstructorApprovalStatus? status)
    {
        var email = UniqueEmail();
        var id = await _factory.CreateUserAsync(email, RoleNames.Instructor, confirmed: true);
        if (status.HasValue)
            await _factory.RunAsync(async sp =>
            {
                var db = sp.GetRequiredService<ApplicationDbContext>();
                db.InstructorProfiles.Add(new InstructorProfile { InstructorProfileId = id,
                    ApprovalStatus = status.Value, AppliedAtUtc = DateTime.UtcNow });
                await db.SaveChangesAsync();
            });
        using var client = NewClient();
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(client, email, EduHubWebFactory.TestPassword)).StatusCode);
        string[] paths = ["/Instructor/Dashboard", "/Instructor/Courses/Create", "/Instructor/Curriculum?courseId=1",
            "/Instructor/LessonMedia/Play?courseId=1&lessonId=1", "/Instructor/LessonResources/Download?courseId=1&lessonId=1&id=1",
            "/Instructor/Quizzes/Edit?courseId=1", "/Instructor/Students", "/Instructor/Analytics",
            "/Instructor/Announcements?courseId=1", "/Instructor/Qa?courseId=1", "/Instructor/MyProfile", "/Instructor/Settings"];
        foreach (var path in paths)
        {
            using var response = await client.GetAsync(path);
            Assert.True(IsAccessDenied(response), $"{path}: {(int)response.StatusCode} {Location(response)}");
        }
        // Send a valid antiforgery token; denial must come from authorization, not a missing token.
        var token = await AntiforgeryTokenAsync(client, "/Account/ChangePassword");
        foreach (var path in new[] { "/Instructor/Courses/Create", "/Instructor/LessonMedia/Upload", "/Instructor/Quizzes/Save" })
        {
            using var response = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
            { ["__RequestVerificationToken"] = token }));
            Assert.True(IsAccessDenied(response), $"{path}: {(int)response.StatusCode} {Location(response)}");
        }
        Assert.True(IsAccessDenied(await client.GetAsync("/Profile")));
        var html = await client.GetStringAsync("/Notifications");
        Assert.DoesNotContain("Instructor workspace", html);
        Assert.DoesNotContain("href=\"/Instructor/Settings\"", html);
        Assert.DoesNotContain("href=\"/Instructor/MyProfile\"", html);
    }

    [Theory]
    [InlineData("approval")]
    [InlineData("active")]
    [InlineData("email")]
    [InlineData("role")]
    public async Task Instructor_policy_rechecks_database_even_with_unchanged_authenticated_claims(string changed)
    {
        var email = UniqueEmail();
        var id = await _factory.CreateUserAsync(email, RoleNames.Instructor, confirmed: true);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            db.InstructorProfiles.Add(new InstructorProfile { InstructorProfileId = id,
                ApprovalStatus = InstructorApprovalStatus.Approved, AppliedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, id.ToString()),
            new Claim(ClaimTypes.Role, RoleNames.Instructor)
        }, "VerificationTest"));
        Task<bool> Allowed() => _factory.QueryAsync(async sp =>
            (await sp.GetRequiredService<IAuthorizationService>().AuthorizeAsync(principal, null, Policies.InstructorOnly)).Succeeded);
        Assert.True(await Allowed()); // Legacy approved account, no new application required.
        using var client = NewClient();
        Assert.Equal(HttpStatusCode.Redirect, (await LoginAsync(client, email, EduHubWebFactory.TestPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Instructor/Courses/Create")).StatusCode);
        var token = await AntiforgeryTokenAsync(client, "/Account/ChangePassword");
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            // Direct updates deliberately do not rotate the security stamp or modify the principal.
            switch (changed)
            {
                case "approval": await db.InstructorProfiles.Where(p => p.InstructorProfileId == id)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.ApprovalStatus, InstructorApprovalStatus.Rejected)); break;
                case "active": await db.ApplicationUsers.Where(u => u.Id == id)
                    .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false)); break;
                case "email": await db.ApplicationUsers.Where(u => u.Id == id)
                    .ExecuteUpdateAsync(s => s.SetProperty(u => u.EmailConfirmed, false)); break;
                case "role": await db.UserRoles.Where(r => r.UserId == id).ExecuteDeleteAsync(); break;
                default: throw new InvalidOperationException(changed);
            }
        });
        Assert.True(principal.IsInRole(RoleNames.Instructor));
        Assert.False(await Allowed());
        using var get = await client.GetAsync("/Instructor/Courses/Create");
        Assert.True(IsAccessDenied(get) || IsRedirectToLogin(get));
        using var post = await client.PostAsync("/Instructor/Courses/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["__RequestVerificationToken"] = token }));
        Assert.True(IsAccessDenied(post) || IsRedirectToLogin(post));
    }

    [Fact]
    public async Task Admin_can_access_admin_area()
    {
        using var client = NewClient();
        await LoginAsync(client, EduHubWebFactory.AdminEmail, EduHubWebFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Admin/Dashboard")).StatusCode);
    }

    [Fact]
    public async Task Student_who_applies_to_teach_stays_a_student_and_cannot_reach_instructor_area()
    {
        var email = UniqueEmail();
        var userId = await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        using var client = NewClient();
        await LoginAsync(client, email, EduHubWebFactory.TestPassword);

        await PostFormAsync(client, "/Profile/ApplyToTeach", "/Profile/ApplyToTeach", new Dictionary<string, string>
        {
            ["Bio"] = "Experienced tutor"
        });

        var pending = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>()
            .InstructorProfiles.AsNoTracking()
            .Where(p => p.InstructorProfileId == userId)
            .Select(p => p.ApprovalStatus)
            .FirstOrDefaultAsync());

        Assert.Equal(InstructorApprovalStatus.Pending, pending);
        Assert.Equal(new[] { RoleNames.Student }, (await _factory.GetStateAsync(email)).Roles);
        Assert.True(IsAccessDenied(await client.GetAsync("/Instructor/Dashboard")));
    }

    [Fact]
    public async Task Return_url_to_external_host_is_ignored_after_login()
    {
        var email = UniqueEmail();
        await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        using var client = NewClient();

        var response = await LoginAsync(client, email, EduHubWebFactory.TestPassword, "https://evil.example/steal");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.DoesNotContain("evil.example", Location(response) ?? string.Empty);
    }

    [Fact]
    public async Task Forgot_password_response_does_not_reveal_whether_an_account_exists()
    {
        var known = UniqueEmail();
        await _factory.CreateUserAsync(known, RoleNames.Student, confirmed: true);
        using var client = NewClient();

        var knownResponse = await PostFormAsync(client, "/Account/ForgotPassword", "/Account/ForgotPassword",
            new Dictionary<string, string> { ["Email"] = known });
        var unknownResponse = await PostFormAsync(client, "/Account/ForgotPassword", "/Account/ForgotPassword",
            new Dictionary<string, string> { ["Email"] = UniqueEmail() });

        Assert.Equal(knownResponse.StatusCode, unknownResponse.StatusCode);
        Assert.Equal(Location(knownResponse), Location(unknownResponse));
    }
}
