using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Services.Abstractions;
using EduHub.Services.Announcements;
using EduHub.Services.Common;
using EduHub.Services.Enrollments;
using EduHub.Services.Exceptions;
using EduHub.Services.Qa;
using EduHub.Tests.Integration.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Engagement;

/// <summary>
/// Enrolment, Q&amp;A and announcements: cross-course authorisation (IDOR-safe 404s), notification
/// writes, pagination and output encoding. Service rules are exercised directly; the XSS test runs over HTTP.
/// </summary>
public class EngagementTests : IClassFixture<EduHubWebFactory>
{
    private static readonly Uri Origin = new("https://localhost");
    private const string LoginPath = "/Account/Login";
    private readonly EduHubWebFactory _factory;

    public EngagementTests(EduHubWebFactory factory) => _factory = factory;

    private sealed record Caller(int? UserId, string? Role) : ICurrentUser
    {
        public bool IsAuthenticated => UserId is not null;
    }

    private static Caller AsStudent(int id) => new(id, RoleNames.Student);
    private static Caller AsInstructor(int id) => new(id, RoleNames.Instructor);

    private Task<int> CreateStudentAsync() =>
        _factory.CreateUserAsync($"eng-s-{Guid.NewGuid():N}@eduhub.test", RoleNames.Student, confirmed: true);

    private async Task<int> CreateInstructorAsync()
    {
        var id = await _factory.CreateUserAsync($"eng-i-{Guid.NewGuid():N}@eduhub.test", RoleNames.Instructor, confirmed: true);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            db.InstructorProfiles.Add(new InstructorProfile
            {
                InstructorProfileId = id,
                ApprovalStatus = InstructorApprovalStatus.Approved,
                AppliedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });
        return id;
    }

    private Task<int> SeedCourseAsync(int instructorId, CourseStatus status = CourseStatus.Published, decimal price = 0m) =>
        _factory.QueryAsync(async sp =>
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
                Code = $"E-{suffix}",
                Slug = $"engage-{suffix}",
                Title = $"Engagement {suffix}",
                Description = "Test description",
                Price = price,
                Status = status,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow
            };
            db.Courses.Add(course);
            await db.SaveChangesAsync();
            return course.CourseId;
        });

    private Task<EnrollmentResult> EnrollAsync(int studentId, int courseId) =>
        _factory.QueryAsync(sp => sp.GetRequiredService<IEnrollmentService>().EnrollFreeAsync(studentId, courseId, CancellationToken.None));

    private Task<int> CountNotificationsAsync(int userId, NotificationType type) =>
        _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == userId && n.Type == type));

    private Task<int> CountEnrollmentsAsync(int studentId, int courseId) =>
        _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Enrollments.AsNoTracking()
            .CountAsync(e => e.StudentId == studentId && e.CourseId == courseId));

    private Task<int> PostQuestionAsync(Caller caller, int courseId, string title, string body) =>
        _factory.QueryAsync(sp => sp.GetRequiredService<IQaService>().PostQuestionAsync(caller, courseId, title, body, CancellationToken.None));

    // CourseService re-checks the ambient ICurrentUser, so announcement calls need a signed-in principal in scope.
    private async Task<T> QueryAsUserAsync<T>(int userId, string role, Func<IServiceProvider, Task<T>> action)
    {
        var accessor = _factory.Services.GetRequiredService<IHttpContextAccessor>();
        var previous = accessor.HttpContext;
        accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim(ClaimTypes.Role, role)], "test"))
        };
        try
        {
            return await _factory.QueryAsync(action);
        }
        finally
        {
            accessor.HttpContext = previous;
        }
    }

    private Task RunAsUserAsync(int userId, string role, Func<IServiceProvider, Task> action) =>
        QueryAsUserAsync<bool>(userId, role, async sp => { await action(sp); return true; });

    private Task<PagedResult<QaQuestionDto>> ListQuestionsAsync(Caller caller, int courseId, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        _factory.QueryAsync(sp => sp.GetRequiredService<IQaService>().ListAsync(caller, courseId, page, pageSize, CancellationToken.None));

    [Fact]
    public async Task FreeEnrolment_IsIdempotent_AndNotifiesStudentOnce()
    {
        var instructor = await CreateInstructorAsync();
        var student = await CreateStudentAsync();
        var course = await SeedCourseAsync(instructor);

        var first = await EnrollAsync(student, course);
        var second = await EnrollAsync(student, course);

        Assert.True(first.Created);
        Assert.False(second.Created);
        Assert.Equal(first.EnrollmentId, second.EnrollmentId);
        Assert.Equal(1, await CountEnrollmentsAsync(student, course));
        Assert.Equal(1, await CountNotificationsAsync(student, NotificationType.Enrollment));
    }

    [Fact]
    public async Task InstructorCannotEnrolInOwnCourse()
    {
        var instructor = await CreateInstructorAsync();
        var course = await SeedCourseAsync(instructor);

        await Assert.ThrowsAsync<ForbiddenException>(() => EnrollAsync(instructor, course));
    }

    [Fact]
    public async Task PaidCourseIsRejectedByFreeEnrolment()
    {
        var instructor = await CreateInstructorAsync();
        var student = await CreateStudentAsync();
        var paid = await SeedCourseAsync(instructor, price: 25m);

        await Assert.ThrowsAsync<ValidationException>(() => EnrollAsync(student, paid));
        Assert.Equal(0, await CountEnrollmentsAsync(student, paid));
    }

    [Fact]
    public async Task UnpublishedCourseIsNotFoundForEnrolment()
    {
        var instructor = await CreateInstructorAsync();
        var student = await CreateStudentAsync();
        var draft = await SeedCourseAsync(instructor, CourseStatus.Draft);

        await Assert.ThrowsAsync<NotFoundException>(() => EnrollAsync(student, draft));
    }

    [Fact]
    public async Task NonEnrolledStudentCannotReadQuestions()
    {
        var instructor = await CreateInstructorAsync();
        var student = await CreateStudentAsync();
        var course = await SeedCourseAsync(instructor);

        await Assert.ThrowsAsync<ForbiddenException>(() => ListQuestionsAsync(AsStudent(student), course));
    }

    [Fact]
    public async Task OtherInstructorGetsNotFoundForQuestionsAndAnswers()
    {
        var owner = await CreateInstructorAsync();
        var intruder = await CreateInstructorAsync();
        var student = await CreateStudentAsync();
        var course = await SeedCourseAsync(owner);
        await EnrollAsync(student, course);
        var question = await PostQuestionAsync(AsStudent(student), course, "Q", "How do I start?");

        await Assert.ThrowsAsync<NotFoundException>(() => ListQuestionsAsync(AsInstructor(intruder), course));
        await Assert.ThrowsAsync<NotFoundException>(() => _factory.RunAsync(sp =>
            sp.GetRequiredService<IQaService>().PostAnswerAsync(AsInstructor(intruder), question, "Nope", CancellationToken.None)));
    }

    [Fact]
    public async Task OwnerAnswerNotifiesQuestionAuthor()
    {
        var owner = await CreateInstructorAsync();
        var student = await CreateStudentAsync();
        var course = await SeedCourseAsync(owner);
        await EnrollAsync(student, course);
        var question = await PostQuestionAsync(AsStudent(student), course, "Q", "Where are the slides?");

        await _factory.RunAsync(sp =>
            sp.GetRequiredService<IQaService>().PostAnswerAsync(AsInstructor(owner), question, "Week one folder.", CancellationToken.None));

        Assert.Equal(1, await CountNotificationsAsync(student, NotificationType.QaAnswer));
    }

    [Fact]
    public async Task StudentCannotAskOnDraftCourse()
    {
        var instructor = await CreateInstructorAsync();
        var student = await CreateStudentAsync();
        var draft = await SeedCourseAsync(instructor, CourseStatus.Draft);

        await Assert.ThrowsAsync<NotFoundException>(() => PostQuestionAsync(AsStudent(student), draft, "Q", "Body"));
    }

    [Fact]
    public async Task QuestionListingPaginatesAndClampsPageSize()
    {
        var instructor = await CreateInstructorAsync();
        var student = await CreateStudentAsync();
        var course = await SeedCourseAsync(instructor);
        await EnrollAsync(student, course);
        for (var i = 1; i <= 3; i++)
        {
            await PostQuestionAsync(AsStudent(student), course, $"Question {i}", $"Body {i}");
        }

        var page1 = await ListQuestionsAsync(AsStudent(student), course, page: 1, pageSize: 2);
        var page2 = await ListQuestionsAsync(AsStudent(student), course, page: 2, pageSize: 2);
        var clamped = await ListQuestionsAsync(AsStudent(student), course, page: 1, pageSize: 500);

        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(3, page1.TotalCount);
        Assert.True(page1.HasNext);
        Assert.False(page1.HasPrevious);
        Assert.Single(page2.Items);
        Assert.True(page2.HasPrevious);
        Assert.False(page2.HasNext);
        Assert.Equal(Paging.MaxPageSize, clamped.PageSize);
    }

    [Fact]
    public async Task OtherInstructorCannotEditOrDeleteAnnouncement()
    {
        var owner = await CreateInstructorAsync();
        var intruder = await CreateInstructorAsync();
        var course = await SeedCourseAsync(owner);
        var announcement = await QueryAsUserAsync(owner, RoleNames.Instructor, sp =>
            sp.GetRequiredService<IAnnouncementService>().CreateAsync(owner, course, "Welcome", "Hello class", CancellationToken.None));

        await Assert.ThrowsAsync<NotFoundException>(() => RunAsUserAsync(intruder, RoleNames.Instructor, sp =>
            sp.GetRequiredService<IAnnouncementService>().UpdateAsync(intruder, announcement, "Hijacked", "x", CancellationToken.None)));
        await Assert.ThrowsAsync<NotFoundException>(() => RunAsUserAsync(intruder, RoleNames.Instructor, sp =>
            sp.GetRequiredService<IAnnouncementService>().DeleteAsync(intruder, announcement, CancellationToken.None)));
    }

    [Fact]
    public async Task PublishingAnnouncementNotifiesOnlyActiveEnrolments()
    {
        var owner = await CreateInstructorAsync();
        var enrolled = await CreateStudentAsync();
        var outsider = await CreateStudentAsync();
        var course = await SeedCourseAsync(owner);
        await EnrollAsync(enrolled, course);

        await RunAsUserAsync(owner, RoleNames.Instructor, sp =>
            sp.GetRequiredService<IAnnouncementService>().CreateAsync(owner, course, "Schedule", "Class moves to 10:00.", CancellationToken.None));

        Assert.Equal(1, await CountNotificationsAsync(enrolled, NotificationType.Announcement));
        Assert.Equal(0, await CountNotificationsAsync(outsider, NotificationType.Announcement));
    }

    [Fact]
    public async Task StudentQuestionTitleIsHtmlEncodedOnInstructorPage()
    {
        var owner = await CreateInstructorAsync();
        var student = await CreateStudentAsync();
        var course = await SeedCourseAsync(owner);
        await EnrollAsync(student, course);

        var studentClient = await SignInAsync(student);        var token = await AntiforgeryTokenAsync(studentClient, $"/Student/Qa/Index?courseId={course}");
        var post = await studentClient.PostAsync($"/Student/Qa/Ask?courseId={course}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["title"] = "<script>alert(1)</script>",
            ["body"] = "<img src=x onerror=alert(2)>",
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);

        var instructorClient = await SignInAsync(owner);
        var html = await instructorClient.GetStringAsync($"/Instructor/Qa/Index?courseId={course}");

        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.Contains("&lt;img src=x onerror=alert(2)&gt;", html);
        Assert.DoesNotContain("<script>alert(1)", html);
        Assert.DoesNotContain("<img src=x onerror", html);
    }

    private HttpClient NewClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = Origin,
        AllowAutoRedirect = false
    });

    private async Task<HttpClient> SignInAsync(int userId)
    {
        var email = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Users
            .AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).SingleAsync());
        var client = NewClient();
        var token = await AntiforgeryTokenAsync(client, LoginPath);
        var login = await client.PostAsync(LoginPath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email!,
            ["Password"] = EduHubWebFactory.TestPassword,
            ["RememberMe"] = "false",
            ["ReturnUrl"] = string.Empty,
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    private static async Task<string> AntiforgeryTokenAsync(HttpClient client, string formPath)
    {
        var html = await client.GetStringAsync(formPath);
        var match = Regex.Match(html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
        Assert.True(match.Success, $"Antiforgery token not found on {formPath}");
        return match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
    }
}
