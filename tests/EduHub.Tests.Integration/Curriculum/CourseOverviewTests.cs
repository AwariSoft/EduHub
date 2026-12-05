using System.Net;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Tests.Integration.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Curriculum;

public class CourseOverviewTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
{
    private readonly EduHubWebFactory _factory = factory;
    private static readonly Uri Origin = new("https://localhost");
    private const string LoginPath = "/Account/Login";
    private sealed record Seeded(int CourseId, int SectionA, int SectionB, int LessonA1, int LessonA2, int LessonB1);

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

    private Task<Seeded> SeedCourseAsync(int instructorId, CourseStatus status = CourseStatus.Draft) => _factory.QueryAsync(async sp =>
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..10];

        var category = new Category { Name = $"Cat {suffix}", Slug = $"cat-{suffix}" };
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var course = new Course
        {
            InstructorProfileId = instructorId,
            CategoryId = category.CategoryId,
            Code = $"C-{suffix}",
            Slug = $"course-{suffix}",
            Title = $"Course {suffix}",
            Description = "Test description",
            Price = 10m,
            Status = status,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };

        var sectionA = new Section { Title = "Section A", OrderIndex = 0 };
        var sectionB = new Section { Title = "Section B", OrderIndex = 1 };
        var a1 = NewLesson("Lesson A1", 0);
        var a2 = NewLesson("Lesson A2", 1);
        var b1 = NewLesson("Lesson B1", 0);
        sectionA.Lessons.Add(a1);
        sectionA.Lessons.Add(a2);
        sectionB.Lessons.Add(b1);
        course.Sections.Add(sectionA);
        course.Sections.Add(sectionB);

        db.Courses.Add(course);
        await db.SaveChangesAsync();

        return new Seeded(course.CourseId, sectionA.SectionId, sectionB.SectionId,
            a1.LessonId, a2.LessonId, b1.LessonId);
    });

    private static Lesson NewLesson(string title, int orderIndex) => new()
    {
        Title = title,
        OrderIndex = orderIndex,
        DurationSeconds = 120,
        VideoUrl = "https://videos.example.test/clip.mp4"
    };



    private static string Details(Seeded s) => $"/Instructor/Courses/Details/{s.CourseId}";

    [Fact]
    public async Task Owner_Sees_Real_Overview_And_Empty_Completion()
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seed = await SeedCourseAsync(account.Id);
        using var client = await SignInAsync(account);
        var html = await client.GetStringAsync(Details(seed));
        Assert.Contains("Instructor Course Details", html);
        Assert.Contains("data-metric=\"students\">0", html);
        Assert.Contains("data-metric=\"videos\">3", html);
        Assert.Contains("6m", html);
        Assert.Contains("No learners currently have access", html);
        Assert.Contains("Preview Curriculum", html);
        Assert.DoesNotContain("View Public Course", html);
    }

    [Fact]
    public async Task Other_Instructor_Cannot_Read_Overview()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seed = await SeedCourseAsync(owner.Id);
        var other = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client = await SignInAsync(other);
        using var response = await client.GetAsync(Details(seed));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_Cannot_Read_Overview()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seed = await SeedCourseAsync(owner.Id);
        using var client = NewClient();
        using var response = await client.GetAsync(Details(seed));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString ?? "");
    }

    [Fact]
    public async Task Soft_Deleted_Course_Is_Not_Visible_To_Owner()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seed = await SeedCourseAsync(owner.Id);
        await _factory.RunAsync(async sp => {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var course = await db.Courses.SingleAsync(c => c.CourseId == seed.CourseId);
            course.IsDeleted = true;
            await db.SaveChangesAsync();
        });
        using var client = await SignInAsync(owner);
        using var response = await client.GetAsync(Details(seed));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
    [Theory]
    [InlineData("curriculum", "Lesson A1")]
    [InlineData("students", "No matching students")]
    [InlineData("analytics", "Enrollment Trends")]
    public async Task Owner_Can_Load_Tab(string tab, string expected)
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seed = await SeedCourseAsync(owner.Id);
        using var client = await SignInAsync(owner);
        var html = await client.GetStringAsync($"/Instructor/Courses/DetailsTab/{seed.CourseId}?tab={tab}");
        Assert.Contains(expected,html);
        Assert.DoesNotContain("<!DOCTYPE html>",html);
    }
    [Theory]
    [InlineData("curriculum")]
    [InlineData("students")]
    [InlineData("analytics")]
    public async Task Other_Instructor_Cannot_Load_Tab(string tab)
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seed = await SeedCourseAsync(owner.Id);
        var other = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client = await SignInAsync(other);
        using var response = await client.GetAsync($"/Instructor/Courses/DetailsTab/{seed.CourseId}?tab={tab}");
        Assert.Equal(HttpStatusCode.NotFound,response.StatusCode);
    }
    [Fact]
    public async Task Instructor_Analytics_Shows_Own_Course()
    {
        var owner=await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seed=await SeedCourseAsync(owner.Id);
        using var client=await SignInAsync(owner);
        var html=await client.GetStringAsync($"/Instructor/Analytics?courseId={seed.CourseId}&period=30");
        Assert.Contains("Enrollment Trends",html);
        Assert.Contains("Last 30 Days",html);
        Assert.Contains("Course Performance Comparison",html);
    }
    [Fact]
    public async Task Instructor_Analytics_Rejects_Foreign_Course()
    {
        var owner=await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seed=await SeedCourseAsync(owner.Id);
        var other=await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var client=await SignInAsync(other);
        using var result=await client.GetAsync($"/Instructor/Analytics?courseId={seed.CourseId}");
        Assert.Equal(HttpStatusCode.NotFound,result.StatusCode);
    }
}
