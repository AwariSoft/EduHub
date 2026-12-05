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

public class InstructorStudentsRecoveryTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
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



    private const string Roster = "/Instructor/Students";
    private async Task<int> EnrollAsync(Seeded course, EnrollmentStatus status = EnrollmentStatus.Active, int days = 0)
    {
        var id = await _factory.CreateUserAsync($"learner-{Guid.NewGuid():N}@eduhub.test", RoleNames.Student, confirmed: true);
        await _factory.RunAsync(async sp => {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            if (!await db.StudentProfiles.AnyAsync(s => s.StudentId == id)) db.StudentProfiles.Add(new StudentProfile { StudentId = id });
            var enrollment = new Enrollment { StudentId = id, CourseId = course.CourseId, Status = status, RevokedAtUtc = status == EnrollmentStatus.Revoked ? DateTime.UtcNow : null, EnrolledAtUtc = DateTime.UtcNow.AddDays(-days) };
            db.Enrollments.Add(enrollment); await db.SaveChangesAsync();
            if (status == EnrollmentStatus.Active) { db.LessonProgresses.Add(new LessonProgress { EnrollmentId = enrollment.EnrollmentId, LessonId = course.LessonA1, CompletedAtUtc = DateTime.UtcNow }); await db.SaveChangesAsync(); }
        });
        return id;
    }
    [Fact]
    public async Task Owner_Can_Open_Standalone_Empty_Roster()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        await SeedCourseAsync(owner.Id);
        using var client = await SignInAsync(owner);
        var html = await client.GetStringAsync(Roster);
        Assert.Contains("My Students", html); Assert.Contains("Your first students are on their way", html); Assert.DoesNotContain("View Public Course", html);
    }
    [Fact]
    public async Task Anonymous_Is_Challenged()
    {
        using var client = NewClient(); using var response = await client.GetAsync(Roster);
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode); Assert.Contains("/Account/Login",response.Headers.Location?.OriginalString ?? "");
    }
    [Fact]
    public async Task Other_Instructor_Cannot_Filter_By_Foreign_Course()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved); var course = await SeedCourseAsync(owner.Id);
        var other = await CreateInstructorAsync(InstructorApprovalStatus.Approved); using var client = await SignInAsync(other);
        using var response = await client.GetAsync($"{Roster}?courseId={course.CourseId}&fragment=true"); Assert.Equal(HttpStatusCode.NotFound,response.StatusCode);
    }
    [Fact]
    public async Task Other_Instructor_Cannot_Open_Foreign_Student_Details()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved); var course = await SeedCourseAsync(owner.Id); var student = await EnrollAsync(course);
        var other = await CreateInstructorAsync(InstructorApprovalStatus.Approved); using var client = await SignInAsync(other);
        using var response = await client.GetAsync($"{Roster}?studentId={student}&fragment=true"); Assert.Equal(HttpStatusCode.NotFound,response.StatusCode);
    }
    [Fact]
    public async Task Owner_Sees_Actual_Progress_And_Details()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved); var course = await SeedCourseAsync(owner.Id); var student = await EnrollAsync(course);
        using var client = await SignInAsync(owner); var html = await client.GetStringAsync($"{Roster}?studentId={student}&fragment=true");
        Assert.Contains("Student Details",html); Assert.Contains("1 of 3 lessons completed",html); Assert.Contains("33%",html); Assert.DoesNotContain("<!DOCTYPE html>",html);
    }
    [Fact]
    public async Task Revoked_Enrollment_Cannot_Open_Details()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved); var course = await SeedCourseAsync(owner.Id); var student = await EnrollAsync(course,EnrollmentStatus.Revoked);
        using var client = await SignInAsync(owner); using var response = await client.GetAsync($"{Roster}?studentId={student}&fragment=true"); Assert.Equal(HttpStatusCode.NotFound,response.StatusCode);
    }
    [Fact]
    public async Task Date_And_Status_Filters_Exclude_Nonmatching_Enrollments()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved); var course = await SeedCourseAsync(owner.Id); await EnrollAsync(course,EnrollmentStatus.Active,45);
        using var client = await SignInAsync(owner); var html = await client.GetStringAsync($"{Roster}?dates=30&status=progress&fragment=true"); Assert.Contains("No matching students yet",html);
        html = await client.GetStringAsync($"{Roster}?dates=90&status=progress&fragment=true"); Assert.Contains("33%",html);
    }
}
