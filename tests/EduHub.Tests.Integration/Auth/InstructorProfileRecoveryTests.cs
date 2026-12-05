using System.Net;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Auth;

public class InstructorProfileRecoveryTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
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

    private const string Profile = "/Instructor/MyProfile";
    private async Task<HttpResponseMessage> SaveAsync(HttpClient client, string name = "Test Teacher", string website = "https://example.test", byte[]? picture = null, string fileName = "avatar.png", bool remove = false)
    {
        var token = await AntiforgeryTokenAsync(client, Profile);
        using var form = new MultipartFormDataContent();
        foreach (var pair in new Dictionary<string,string> { ["__RequestVerificationToken"] = token, ["DisplayName"] = name, ["Title"] = "C# Instructor", ["Bio"] = "Practical teaching", ["Expertise"] = "C#, SQL", ["Website"] = website, ["LinkedIn"] = "https://linkedin.com/in/test-teacher", ["GitHub"] = "https://github.com/test-teacher", ["RemovePicture"] = remove ? "true" : "false", ["Email"] = "not-my-email@example.test" })
            form.Add(new StringContent(pair.Value),pair.Key);
        if (picture is not null) form.Add(new ByteArrayContent(picture),"Picture",fileName);
        return await client.PostAsync(Profile,form);
    }
    [Fact]
    public async Task ApprovedInstructorCanSaveMetadataWithoutChangingEmail()
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client = await SignInAsync(account);
        Assert.Equal(HttpStatusCode.Redirect, (await SaveAsync(client)).StatusCode);
        var saved = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.Include(p=>p.User).AsNoTracking().SingleAsync(p=>p.InstructorProfileId==account.Id));
        Assert.Equal("Test Teacher",saved.User.DisplayName);
        Assert.Equal(account.Email,saved.User.Email);
        Assert.Equal("C# Instructor",saved.ProfessionalTitle);
        Assert.Equal("Practical teaching",saved.Bio);
        Assert.Equal("C#, SQL",saved.Expertise);
        Assert.Equal("https://example.test",saved.WebsiteUrl);
        Assert.Equal("https://linkedin.com/in/test-teacher",saved.LinkedInUrl);
        Assert.Equal("https://github.com/test-teacher",saved.GitHubUrl);
    }
    [Fact]
    public async Task UnsafeLinkIsRejectedWithoutSaving()
    {
        var account=await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client=await SignInAsync(account);
        Assert.Equal(HttpStatusCode.OK,(await SaveAsync(client,website:"javascript:alert(1)")).StatusCode);
        Assert.Null(await _factory.QueryAsync(sp=>sp.GetRequiredService<ApplicationDbContext>().InstructorProfiles.Where(p=>p.InstructorProfileId==account.Id).Select(p=>p.WebsiteUrl).SingleAsync()));
    }
    [Fact]
    public async Task AnonymousAndStudentCannotOpenInstructorEditor()
    {
        using var anonymous=NewClient();
        Assert.Equal(HttpStatusCode.Redirect,(await anonymous.GetAsync(Profile)).StatusCode);
        var email=$"profile-student-{Guid.NewGuid():N}@eduhub.test";
        var id=await _factory.CreateUserAsync(email,RoleNames.Student,confirmed:true);
        using var student=await SignInAsync(new Account(id,email));
        var response=await student.GetAsync(Profile);
        Assert.Contains(response.StatusCode,new[]{HttpStatusCode.Redirect,HttpStatusCode.Forbidden});
    }
    [Fact]
    public async Task MissingAntiforgeryTokenIsRejected()
    {
        var account=await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client=await SignInAsync(account);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsync(Profile,new FormUrlEncodedContent(new Dictionary<string,string>{{"DisplayName","Test"}}))).StatusCode);
    }
    [Fact]
    public async Task AvatarRoundTripInvalidReplacementAndRemoval()
    {
        var account=await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client=await SignInAsync(account);
        using var bitmap=new SkiaSharp.SKBitmap(16,16);
        bitmap.Erase(SkiaSharp.SKColors.Purple);
        using var image=SkiaSharp.SKImage.FromBitmap(bitmap);
        using var png=image.Encode(SkiaSharp.SKEncodedImageFormat.Png,100);
        Assert.Equal(HttpStatusCode.Redirect,(await SaveAsync(client,picture:png.ToArray())).StatusCode);
        var original=await client.GetByteArrayAsync("/Avatar");
        Assert.NotEmpty(original);
        var other=await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var otherClient=await SignInAsync(other);
        Assert.Equal(HttpStatusCode.NotFound,(await otherClient.GetAsync($"/Avatar?userId={account.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await SaveAsync(client,picture:new byte[]{1,2,3})).StatusCode);
        Assert.Equal(original,await client.GetByteArrayAsync("/Avatar"));
        Assert.Equal(HttpStatusCode.Redirect,(await SaveAsync(client,remove:true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/Avatar")).StatusCode);
    }
}
