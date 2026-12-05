using System.Net;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Seed;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Auth;

public class StudentUiRecoveryTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
{
    private HttpClient NewClient() => factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
    });

    private static async Task<string> TokenAsync(HttpClient client, string path)
    {
        var html = await client.GetStringAsync(path);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
        Assert.True(token.Success, $"Missing antiforgery token: {path}");
        return token.Groups[1].Success ? token.Groups[1].Value : token.Groups[2].Value;
    }

    private async Task<(HttpClient Client, int Id, string Email)> SignInAsync()
    {
        var email = $"student-ui-{Guid.NewGuid():N}@eduhub.test";
        var id = await factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        var client = NewClient();
        var token = await TokenAsync(client, "/Account/Login");
        using var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string,string>
        {
            ["Email"] = email, ["Password"] = EduHubWebFactory.TestPassword,
            ["RememberMe"] = "false", ["ReturnUrl"] = string.Empty, ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return (client, id, email);
    }

    [Fact]
    public async Task NewStudentPagesUseRecoveryLayoutsAndPublicCatalogRoute()
    {
        var session = await SignInAsync();
        using var client = session.Client;
        var dashboard = await client.GetStringAsync("/Student/Dashboard");
        Assert.Contains("eh-student-dashboard", dashboard);
        Assert.Contains("Your learning journey starts here!", dashboard);
        Assert.Contains("href=\"/courses\"", dashboard);
        Assert.Contains("eh-student-profile-identity", await client.GetStringAsync("/Profile"));
        Assert.Contains("eh-student-profile-edit", await client.GetStringAsync("/Profile/Edit"));
        Assert.Contains("No certificates earned yet", await client.GetStringAsync("/Student/Certificates"));
        Assert.Contains("Your cart is empty", await client.GetStringAsync("/cart"));
    }

    [Fact]
    public async Task StudentProfileEditPersistsOwnDetailsAndRejectsEmailTampering()
    {
        var session = await SignInAsync();
        using var client = session.Client;
        var token = await TokenAsync(client, "/Profile/Edit");
        using var form = new MultipartFormDataContent();
        foreach (var field in new Dictionary<string,string>
        {
            ["__RequestVerificationToken"] = token, ["DisplayName"] = "Updated Student", ["StudentPreferences"] = "C#, SQL",
            ["Email"] = "not-the-student@example.test", ["RemovePicture"] = "false"
        }) form.Add(new StringContent(field.Value), field.Key);
        using var response = await client.PostAsync("/Profile/Edit", form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var saved = await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().StudentProfiles
            .Include(s => s.User).AsNoTracking().SingleAsync(s => s.StudentId == session.Id));
        Assert.Equal("Updated Student", saved.User.DisplayName);
        Assert.Equal(session.Email, saved.User.Email);
        Assert.Equal("C#, SQL", saved.Preferences);
        Assert.Contains("Updated Student", await client.GetStringAsync("/Profile"));
        using var unauthorized = NewClient();
        using var anonymous = await unauthorized.GetAsync("/Profile/Edit");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
    }
}
