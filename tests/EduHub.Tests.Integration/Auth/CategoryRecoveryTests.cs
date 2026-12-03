using System.Net;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Seed;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Auth;

public class CategoryRecoveryTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
{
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
    [Fact]
    public async Task Starter_categories_require_admin_and_are_idempotent()
    {
        using var admin = Client(); using var anon = Client(); using var student = Client();
        const string list = "/Admin/Categories";
        const string seed = list + "/AddStarter";
        Assert.Equal(HttpStatusCode.Redirect, (await anon.GetAsync(list)).StatusCode);
        var email = $"category-{Guid.NewGuid():N}@eduhub.test";
        await factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(student, "/Account/Login", "/Account/Login", new() { ["Email"] = email, ["Password"] = EduHubWebFactory.TestPassword })).StatusCode);
        var denied = await student.GetAsync(list);
        Assert.True(denied.StatusCode == HttpStatusCode.Forbidden || denied.Headers.Location?.ToString().Contains("AccessDenied") == true);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, "/Account/Login", "/Account/Login", new() { ["Email"] = EduHubWebFactory.AdminEmail, ["Password"] = EduHubWebFactory.AdminPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(seed, new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, list, seed, new())).StatusCode);
        var count = await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Categories.CountAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await Post(admin, list, seed, new())).StatusCode);
        Assert.Equal(count, await factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Categories.CountAsync()));
        Assert.Contains("Programming", await admin.GetStringAsync(list));
        Assert.Contains("Categories", await admin.GetStringAsync("/Admin/WorkspaceSearch?q=categories"));
    }
}
