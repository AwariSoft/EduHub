using System.Net;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Auth;

public class InstructorApplicationRecoveryTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
{
    private const string Queue = "/Admin/InstructorApplications";
    private HttpClient Client() => factory.CreateClient(new WebApplicationFactoryClientOptions
    { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
    private static async Task<HttpResponseMessage> Post(HttpClient client, string form, string target, Dictionary<string,string> fields)
    {
        var html = await client.GetStringAsync(form);
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
        Assert.True(match.Success);
        fields["__RequestVerificationToken"] = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        return await client.PostAsync(target, new FormUrlEncodedContent(fields));
    }
    private static async Task Login(HttpClient client, string email, string password) =>
        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, "/Account/Login", "/Account/Login", new() { ["Email"] = email, ["Password"] = password })).StatusCode);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Admin_decision_is_authorized_and_applied_once(bool approve)
    {
        using var student = Client(); using var admin = Client(); using var anonymous = Client();
        var email = $"application-{Guid.NewGuid():N}@eduhub.test";
        var id = await factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        await Login(student, email, EduHubWebFactory.TestPassword);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(student, "/Profile/ApplyToTeach", "/Profile/ApplyToTeach", new() { ["Bio"] = "C# instructor" })).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await anonymous.GetAsync(Queue)).StatusCode);
        var denied = await student.GetAsync(Queue);
        Assert.True(denied.StatusCode == HttpStatusCode.Forbidden || denied.Headers.Location?.ToString().Contains("AccessDenied") == true);
        var review = $"{Queue}/Review/{id}";
        var target = $"{Queue}/{(approve ? "Approve" : "Reject")}/{id}";
        var deniedPost = await Post(student, "/Profile/ApplyToTeach", target, new());
        Assert.True(deniedPost.StatusCode == HttpStatusCode.Forbidden || deniedPost.Headers.Location?.ToString().Contains("AccessDenied") == true);
        await Login(admin, EduHubWebFactory.AdminEmail, EduHubWebFactory.AdminPassword);
        Assert.Contains(email, await admin.GetStringAsync(Queue));
        Assert.Contains("C# instructor", await admin.GetStringAsync(review));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(target, new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, review, target, new())).StatusCode);
        Assert.DoesNotContain(email, await admin.GetStringAsync(Queue));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(review)).StatusCode);
        // The admin dashboard contains an antiforgery-protected sign-out form.
        Assert.Equal(HttpStatusCode.NotFound, (await Post(admin, "/Admin/Dashboard", target, new())).StatusCode);
        var state = await factory.GetStateAsync(email);
        Assert.Equal(new[] { approve ? RoleNames.Instructor : RoleNames.Student }, state.Roles);
        var status = await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.AsNoTracking().Where(p => p.InstructorProfileId == id).Select(p => p.ApprovalStatus).SingleAsync());
        Assert.Equal(approve ? InstructorApprovalStatus.Approved : InstructorApprovalStatus.Rejected, status);
        using var fresh = Client(); await Login(fresh, email, EduHubWebFactory.TestPassword);
        if (approve) Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync("/Instructor/Dashboard")).StatusCode);
        else Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync("/Student/Dashboard")).StatusCode);
    }
}
