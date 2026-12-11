using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Tests.Integration.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Curriculum;

/// <summary>
/// Curriculum builder over HTTP against the real pipeline: authentication, ownership, draft-state,
/// identifier validation, antiforgery, transactional ordering and database persistence.
/// </summary>
public class CurriculumBuilderTests : IClassFixture<EduHubWebFactory>
{
    private static readonly Uri Origin = new("https://localhost");
    private const string LoginPath = "/Account/Login";
    private readonly EduHubWebFactory _factory;

    public CurriculumBuilderTests(EduHubWebFactory factory) => _factory = factory;

    // Course layout used by most tests: section A holds A1, A2; section B holds B1.
    private sealed record Seeded(int CourseId, int SectionA, int SectionB, int LessonA1, int LessonA2, int LessonB1);

    private sealed record Account(int Id, string Email);

    private sealed record SectionRow(int SectionId, int CourseId, int OrderIndex, string Title);

    private sealed record LessonRow(int LessonId, int SectionId, int OrderIndex, string Title, int DurationSeconds, string? VideoUrl);

    private HttpClient NewClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = Origin,
        AllowAutoRedirect = false
    });

    private static string IndexPath(int courseId) => $"/Instructor/Curriculum/Index?courseId={courseId}";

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

    /// <summary>Posts a form action on the builder. The token is read from the builder page, as a browser would.</summary>
    // tokenCourseId: the builder page the token is read from. Defaults to the target course.
    private static async Task<HttpResponseMessage> PostActionAsync(
        HttpClient client, int courseId, string action, IDictionary<string, string> fields, bool includeToken = true, int? tokenCourseId = null)
    {
        var body = new Dictionary<string, string>(fields);
        if (includeToken)
        {
            body["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, IndexPath(tokenCourseId ?? courseId));
        }

        return await client.PostAsync($"/Instructor/Curriculum/{action}?courseId={courseId}", new FormUrlEncodedContent(body));
    }

    private static async Task<HttpResponseMessage> PostLayoutAsync(
        HttpClient client, int courseId, object payload, bool includeToken = true, int? tokenCourseId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/Instructor/Curriculum/SaveLayout?courseId={courseId}")
        {
            Content = JsonContent.Create(payload)
        };
        if (includeToken)
        {
            request.Headers.Add("RequestVerificationToken", await AntiforgeryTokenAsync(client, IndexPath(tokenCourseId ?? courseId)));
        }

        return await client.SendAsync(request);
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

    private Task<string> SnapshotAsync(int courseId) => _factory.QueryAsync(async sp =>
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var sections = await db.Sections.AsNoTracking()
            .Where(s => s.CourseId == courseId)
            .OrderBy(s => s.OrderIndex)
            .Select(s => new SectionRow(s.SectionId, s.CourseId, s.OrderIndex, s.Title))
            .ToListAsync();
        var lessons = await db.Lessons.AsNoTracking()
            .Where(l => l.Section.CourseId == courseId)
            .OrderBy(l => l.SectionId).ThenBy(l => l.OrderIndex)
            .Select(l => new LessonRow(l.LessonId, l.SectionId, l.OrderIndex, l.Title, l.DurationSeconds, l.VideoUrl))
            .ToListAsync();
        return JsonSerializer.Serialize(new { sections, lessons });
    });

    private static object Layout(params (int SectionId, int[] LessonIds)[] sections) => new
    {
        sections = sections.Select(s => new { sectionId = s.SectionId, lessonIds = s.LessonIds }).ToArray()
    };

    private static Dictionary<string, string> LessonFields(string title, int minutes, int seconds, string? videoUrl = "https://videos.example.test/x.mp4") => new()
    {
        ["Title"] = title,
        ["DurationMinutes"] = minutes.ToString(),
        ["DurationSeconds"] = seconds.ToString(),
        ["Description"] = string.Empty,
        ["VideoUrl"] = videoUrl ?? string.Empty,
        ["IsFreePreview"] = "false"
    };

    private sealed record AttachedVideo(string Upload, string? Video, string? Poster);

    private Task<AttachedVideo> AttachVideoAsync(int lessonId, VideoStatus status) => _factory.QueryAsync(async sp =>
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var ready = status == VideoStatus.Ready;
        var video = new VideoAsset
        {
            LessonId = lessonId,
            Status = status,
            UploadBlobName = $"{Guid.NewGuid():N}.mp4",
            VideoBlobName = ready ? $"{Guid.NewGuid():N}.mp4" : null,
            PosterBlobName = ready ? $"{Guid.NewGuid():N}.jpg" : null,
            SourceContentType = "video/mp4",
            ExpectedSizeBytes = 1024,
            UploadExpiresAtUtc = DateTime.UtcNow.AddHours(1),
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
        db.VideoAssets.Add(video);
        await db.SaveChangesAsync();
        return new AttachedVideo(video.UploadBlobName, video.VideoBlobName, video.PosterBlobName);
    });

    private Task<(bool Lesson, bool Video)> RowsExistAsync(int lessonId) => _factory.QueryAsync(async sp =>
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var lesson = await db.Lessons.IgnoreQueryFilters().AnyAsync(l => l.LessonId == lessonId);
        var video = await db.VideoAssets.IgnoreQueryFilters().AnyAsync(v => v.LessonId == lessonId);
        return (lesson, video);
    });

    [Fact]
    public async Task Deleting_a_lesson_with_a_video_removes_the_row_and_its_blobs()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var attached = await AttachVideoAsync(seeded.LessonA1, VideoStatus.Ready);
        var client = await SignInAsync(instructor);

        var response = await client.PostAsync(
            $"/Instructor/Curriculum/DeleteLesson?courseId={seeded.CourseId}&lessonId={seeded.LessonA1}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, IndexPath(seeded.CourseId))
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var rows = await RowsExistAsync(seeded.LessonA1);
        Assert.False(rows.Lesson);
        Assert.False(rows.Video);
        Assert.Contains(("uploads", attached.Upload), _factory.Media.Deleted);
        Assert.Contains(("videos", attached.Video!), _factory.Media.Deleted);
        Assert.Contains(("videos", attached.Poster!), _factory.Media.Deleted);
    }

    [Fact]
    public async Task Deleting_a_section_with_a_video_removes_its_rows_and_blobs()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var attached = await AttachVideoAsync(seeded.LessonB1, VideoStatus.Uploaded);
        var client = await SignInAsync(instructor);

        var response = await PostActionAsync(client, seeded.CourseId, "DeleteSection", new Dictionary<string, string>
        {
            ["sectionId"] = seeded.SectionB.ToString()
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var rows = await RowsExistAsync(seeded.LessonB1);
        Assert.False(rows.Lesson);
        Assert.False(rows.Video);
        Assert.Contains(("uploads", attached.Upload), _factory.Media.Deleted);
    }

    [Fact]
    public async Task A_video_being_processed_blocks_lesson_delete_and_keeps_its_rows()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var attached = await AttachVideoAsync(seeded.LessonA2, VideoStatus.Processing);
        var client = await SignInAsync(instructor);

        var response = await client.PostAsync(
            $"/Instructor/Curriculum/DeleteLesson?courseId={seeded.CourseId}&lessonId={seeded.LessonA2}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, IndexPath(seeded.CourseId))
            }));

        // Conflicts redirect back to the builder with an error message; nothing is removed.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var rows = await RowsExistAsync(seeded.LessonA2);
        Assert.True(rows.Lesson);
        Assert.True(rows.Video);
        Assert.DoesNotContain(("uploads", attached.Upload), _factory.Media.Deleted);
    }

    [Fact]
    public async Task Anonymous_user_is_redirected_to_login()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        using var client = NewClient();

        var response = await client.GetAsync(IndexPath(seeded.CourseId));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Owner_layout_persists_sections_and_lesson_moves_in_one_save()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var client = await SignInAsync(instructor);

        // Reverse the sections and move A2 into section B ahead of B1.
        var response = await PostLayoutAsync(client, seeded.CourseId, Layout(
            (seeded.SectionB, new[] { seeded.LessonA2, seeded.LessonB1 }),
            (seeded.SectionA, new[] { seeded.LessonA1 })));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var sections = await db.Sections.AsNoTracking().Where(s => s.CourseId == seeded.CourseId)
                .ToDictionaryAsync(s => s.SectionId);
            Assert.Equal(0, sections[seeded.SectionB].OrderIndex);
            Assert.Equal(1, sections[seeded.SectionA].OrderIndex);

            var lessons = await db.Lessons.AsNoTracking().ToDictionaryAsync(l => l.LessonId);
            Assert.Equal(seeded.SectionB, lessons[seeded.LessonA2].SectionId);
            Assert.Equal(0, lessons[seeded.LessonA2].OrderIndex);
            Assert.Equal(1, lessons[seeded.LessonB1].OrderIndex);
            Assert.Equal(seeded.SectionA, lessons[seeded.LessonA1].SectionId);
            Assert.Equal(0, lessons[seeded.LessonA1].OrderIndex);
        });
    }

    [Fact]
    public async Task Deleting_a_section_removes_its_lessons_and_compacts_the_remaining_order()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var client = await SignInAsync(instructor);

        var response = await PostActionAsync(client, seeded.CourseId, "DeleteSection", new Dictionary<string, string>
        {
            ["sectionId"] = seeded.SectionA.ToString()
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var snapshot = await SnapshotAsync(seeded.CourseId);
        Assert.DoesNotContain("Lesson A1", snapshot);
        Assert.DoesNotContain("Lesson A2", snapshot);
        Assert.Contains("\"OrderIndex\":0,\"Title\":\"Section B\"", snapshot);
    }

    [Fact]
    public async Task Layout_with_duplicate_section_id_is_rejected_and_nothing_is_written()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var client = await SignInAsync(instructor);
        var before = await SnapshotAsync(seeded.CourseId);

        var response = await PostLayoutAsync(client, seeded.CourseId, Layout(
            (seeded.SectionA, new[] { seeded.LessonA1, seeded.LessonA2 }),
            (seeded.SectionA, new[] { seeded.LessonB1 })));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
    }

    [Fact]
    public async Task Layout_referencing_a_lesson_from_another_course_returns_not_found_and_writes_nothing()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var other = await SeedCourseAsync(instructor.Id);
        var client = await SignInAsync(instructor);
        var before = await SnapshotAsync(seeded.CourseId);

        var response = await PostLayoutAsync(client, seeded.CourseId, Layout(
            (seeded.SectionA, new[] { seeded.LessonA1, other.LessonA1 }),
            (seeded.SectionB, new[] { seeded.LessonA2, seeded.LessonB1 })));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
    }

    [Fact]
    public async Task Stale_layout_that_omits_a_current_lesson_returns_conflict_and_writes_nothing()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var client = await SignInAsync(instructor);
        var before = await SnapshotAsync(seeded.CourseId);

        // B1 was added in another window after this page loaded.
        var response = await PostLayoutAsync(client, seeded.CourseId, Layout(
            (seeded.SectionA, new[] { seeded.LessonA2, seeded.LessonA1 }),
            (seeded.SectionB, Array.Empty<int>())));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
    }

    [Fact]
    public async Task Layout_without_antiforgery_token_is_rejected()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var client = await SignInAsync(instructor);
        var before = await SnapshotAsync(seeded.CourseId);

        var response = await PostLayoutAsync(client, seeded.CourseId, Layout(
            (seeded.SectionB, new[] { seeded.LessonB1 }),
            (seeded.SectionA, new[] { seeded.LessonA1, seeded.LessonA2 })), includeToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
    }

    [Fact]
    public async Task Another_instructor_cannot_view_or_reorder_a_course_they_do_not_own()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var intruder = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(owner.Id);
        // The intruder holds a valid token from their own course, then targets the owner's course.
        var ownCourse = await SeedCourseAsync(intruder.Id);
        var client = await SignInAsync(intruder);
        var before = await SnapshotAsync(seeded.CourseId);

        var view = await client.GetAsync(IndexPath(seeded.CourseId));
        var reorder = await PostLayoutAsync(client, seeded.CourseId, Layout(
            (seeded.SectionB, new[] { seeded.LessonB1 }),
            (seeded.SectionA, new[] { seeded.LessonA1, seeded.LessonA2 })), tokenCourseId: ownCourse.CourseId);
        var add = await PostActionAsync(client, seeded.CourseId, "AddSection", new Dictionary<string, string>
        {
            ["title"] = "Intruder section"
        }, tokenCourseId: ownCourse.CourseId);

        Assert.Equal(HttpStatusCode.NotFound, view.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, reorder.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, add.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
    }

    [Fact]
    public async Task Unapproved_instructor_is_denied_the_builder()
    {
        var pending = await CreateInstructorAsync(InstructorApprovalStatus.Pending);
        var seeded = await SeedCourseAsync(pending.Id);
        var client = await SignInAsync(pending);

        var response = await client.GetAsync(IndexPath(seeded.CourseId));

        Assert.True(
            response.StatusCode == HttpStatusCode.Forbidden ||
            (response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location!.ToString().Contains("AccessDenied", StringComparison.OrdinalIgnoreCase)),
            $"Expected access denied, got {(int)response.StatusCode} {response.Headers.Location}");
    }

    [Fact]
    public async Task Published_course_rejects_layout_changes_and_writes_nothing()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id, CourseStatus.Published);
        var client = await SignInAsync(instructor);
        var before = await SnapshotAsync(seeded.CourseId);

        var response = await PostLayoutAsync(client, seeded.CourseId, Layout(
            (seeded.SectionB, new[] { seeded.LessonB1 }),
            (seeded.SectionA, new[] { seeded.LessonA1, seeded.LessonA2 })));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
    }

    [Fact]
    public async Task Lesson_with_zero_duration_is_rejected_and_not_changed()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var client = await SignInAsync(instructor);
        var before = await SnapshotAsync(seeded.CourseId);

        var fields = LessonFields("Changed title", minutes: 0, seconds: 0);
        fields["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, IndexPath(seeded.CourseId));
        var response = await client.PostAsync(
            $"/Instructor/Curriculum/UpdateLesson?courseId={seeded.CourseId}&lessonId={seeded.LessonA1}",
            new FormUrlEncodedContent(fields));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
    }

    [Fact]
    public async Task Lesson_with_non_https_video_url_is_rejected_and_not_added()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var client = await SignInAsync(instructor);
        var before = await SnapshotAsync(seeded.CourseId);

        var fields = LessonFields("Unsafe lesson", minutes: 5, seconds: 0, videoUrl: "http://videos.example.test/x.mp4");
        fields["SectionId"] = seeded.SectionA.ToString();
        var response = await PostActionAsync(client, seeded.CourseId, "AddLesson", fields);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
    }

    [Fact]
    public async Task Removing_an_unknown_lesson_returns_not_found()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var client = await SignInAsync(instructor);
        var before = await SnapshotAsync(seeded.CourseId);

        var response = await client.PostAsync(
            $"/Instructor/Curriculum/DeleteLesson?courseId={seeded.CourseId}&lessonId=987654",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, IndexPath(seeded.CourseId))
            }));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
    }

    [Fact]
    public async Task Move_outside_the_list_is_a_no_op_and_invalid_delta_is_rejected()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(instructor.Id);
        var client = await SignInAsync(instructor);
        var before = await SnapshotAsync(seeded.CourseId);

        var firstUp = await PostActionAsync(client, seeded.CourseId, "MoveSection", new Dictionary<string, string>
        {
            ["sectionId"] = seeded.SectionA.ToString(),
            ["delta"] = "-1"
        });
        var invalidDelta = await PostActionAsync(client, seeded.CourseId, "MoveLesson", new Dictionary<string, string>
        {
            ["lessonId"] = seeded.LessonA1.ToString(),
            ["delta"] = "5"
        });

        Assert.Equal(HttpStatusCode.Redirect, firstUp.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidDelta.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
    }
    [Fact]
    public async Task InstructorRecovery_RosterRejectsForeignCourseAndShowsOwnedCourse()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var other = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(owner.Id, CourseStatus.Published);
        var studentId = await _factory.CreateUserAsync($"roster-{Guid.NewGuid():N}@eduhub.test", RoleNames.Student, confirmed: true);
        var revokedId = await _factory.CreateUserAsync($"roster-revoked-{Guid.NewGuid():N}@eduhub.test", RoleNames.Student, confirmed: true);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var student = await db.ApplicationUsers.SingleAsync(u => u.Id == studentId);
            student.DisplayName = "Roster visible learner";
            var revoked = await db.ApplicationUsers.SingleAsync(u => u.Id == revokedId);
            revoked.DisplayName = "Roster revoked learner";
            db.Enrollments.AddRange(
                new Enrollment { StudentId = studentId, CourseId = seeded.CourseId, Status = EnrollmentStatus.Active, EnrolledAtUtc = DateTime.UtcNow },
                new Enrollment { StudentId = revokedId, CourseId = seeded.CourseId, Status = EnrollmentStatus.Revoked, EnrolledAtUtc = DateTime.UtcNow, RevokedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        using var ownerClient = await SignInAsync(owner);
        using var otherClient = await SignInAsync(other);
        var path = $"/Instructor/Students/Index?courseId={seeded.CourseId}";
        var html = await ownerClient.GetStringAsync(path);
        Assert.Contains("Roster visible learner", html);
        Assert.DoesNotContain("Roster revoked learner", html);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task InstructorRecovery_DashboardAndCourseSearchRender()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        await SeedCourseAsync(owner.Id);
        using var client = await SignInAsync(owner);
        var dashboard = await client.GetStringAsync("/Instructor/Dashboard");
        Assert.Contains("Unique learners with access", dashboard);
        Assert.Contains("Recorded earnings", dashboard);
        var listing = await client.GetStringAsync("/Instructor/Courses?task=students");
        Assert.Contains("View students", listing);
        var empty = await client.GetStringAsync("/Instructor/Courses?q=__no_such_course__");
        Assert.Contains("No matching courses", empty);
    }
    [Fact]
    public async Task InstructorRecovery_EarningsSubtractRefundReversalsAndExcludePending()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(owner.Id, CourseStatus.Published);
        var studentId = await _factory.CreateUserAsync($"earnings-{Guid.NewGuid():N}@eduhub.test", RoleNames.Student, confirmed: true);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var course = await db.Courses.SingleAsync(c => c.CourseId == seeded.CourseId);
            var graph = new EduHub.Tests.Integration.Commerce.GraphIds(studentId, owner.Id, course.CourseId, course.CategoryId);
            var order = await EduHub.Tests.Integration.Commerce.CommerceFixtures.AddOrderAsync(db, graph, OrderStatus.Paid);
            await EduHub.Tests.Integration.Commerce.CommerceFixtures.AddOrderAsync(db, graph, OrderStatus.Pending);
            order.Status = OrderStatus.PartiallyRefunded;
            order.PaidAtUtc = DateTime.UtcNow;
            order.RefundedTotal = 5m;
            order.RefundedAtUtc = DateTime.UtcNow;
            var refund = new OrderRefund { OrderId = order.OrderId, StripeRefundId = $"re_test_{Guid.NewGuid():N}", Amount = 5m, Currency = "USD", CreatedAtUtc = DateTime.UtcNow };
            refund.ItemRefunds.Add(new OrderItemRefund { OrderItemId = order.Items.Single().OrderItemId, Amount = 5m, PlatformFeeReversed = 1m, InstructorEarningReversed = 4m });
            db.OrderRefunds.Add(refund);
            await db.SaveChangesAsync();
        });
        using var client = await SignInAsync(owner);
        var html = await client.GetStringAsync("/Instructor/Dashboard");
        Assert.Contains("USD 4.00", html);
        Assert.DoesNotContain("USD 12.00", html);
    }

    [Fact]
    public async Task CourseCompletion_CreateUploadPersistAndRemove_WithOwnerOnlyDraftAccess()
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(account.Id);
        var categoryId = await _factory.QueryAsync(async sp => await sp.GetRequiredService<ApplicationDbContext>()
            .Courses.Where(c => c.CourseId == seeded.CourseId).Select(c => c.CategoryId).SingleAsync());
        using var client = await SignInAsync(account);
        const string create = "/Instructor/Courses/Create";
        var token = await AntiforgeryTokenAsync(client, create);
        using var bitmap = new SkiaSharp.SKBitmap(16, 16);
        bitmap.Erase(SkiaSharp.SKColors.Purple);
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        using var body = new MultipartFormDataContent();
        void Add(string name, string value) => body.Add(new StringContent(value), name);
        Add("__RequestVerificationToken", token); Add("Title", "Thumbnail integration test");
        Add("Description", "**Bold** and <script>alert(1)</script>"); Add("DescriptionIsFormatted", "true");
        Add("ShortDescription", "A real summary"); Add("Language", "ar"); Add("CategoryId", categoryId.ToString());
        Add("Level", "0"); Add("Price", "0"); Add("intent", "draft");
        body.Add(new ByteArrayContent(png.ToArray()), "Thumbnail", "cover.png");
        using var response = await client.PostAsync(create, body);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var saved = await _factory.QueryAsync(async sp => await sp.GetRequiredService<ApplicationDbContext>()
            .Courses.AsNoTracking().SingleAsync(c => c.InstructorProfileId == account.Id && c.Title == "Thumbnail integration test"));
        Assert.Equal("A real summary", saved.ShortDescription); Assert.Equal("ar", saved.Language);
        Assert.True(saved.DescriptionIsFormatted); Assert.NotNull(saved.ThumbnailPath);
        var url = $"/course-thumbnails/{saved.CourseId}";
        using var owned = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, owned.StatusCode);
        Assert.Equal("image/png", owned.Content.Headers.ContentType?.MediaType);
        using var anonymous = NewClient();
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(url)).StatusCode);
        var foreign = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        using var other = await SignInAsync(foreign);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(url)).StatusCode);
        var edit = $"/Instructor/Courses/Edit/{saved.CourseId}";
        var editToken = await AntiforgeryTokenAsync(client, edit);
        using var replacement = new MultipartFormDataContent();
        var editFields = new Dictionary<string,string>
        {
            ["__RequestVerificationToken"] = editToken, ["Title"] = saved.Title, ["Description"] = saved.Description,
            ["ShortDescription"] = "A real summary", ["Language"] = "ar", ["DescriptionIsFormatted"] = "true",
            ["CategoryId"] = categoryId.ToString(), ["Level"] = "0", ["Price"] = "0",
            ["RowVersion"] = Convert.ToBase64String(saved.RowVersion)
        };
        foreach (var field in editFields) replacement.Add(new StringContent(field.Value), field.Key);
        replacement.Add(new ByteArrayContent(png.ToArray()), "Thumbnail", "replacement.png");
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync(edit, replacement)).StatusCode);
        var replaced = await _factory.QueryAsync(async sp => await sp.GetRequiredService<ApplicationDbContext>()
            .Courses.AsNoTracking().SingleAsync(c => c.CourseId == saved.CourseId));
        Assert.NotEqual(saved.ThumbnailPath, replaced.ThumbnailPath);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
        // An approved profile alone is insufficient for private thumbnail access when email confirmation is revoked.
        using var unconfirmedClient = await SignInAsync(account);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            await db.ApplicationUsers.Where(u => u.Id == account.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.EmailConfirmed, false));
        });
        Assert.Equal(HttpStatusCode.NotFound, (await unconfirmedClient.GetAsync(url)).StatusCode);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            await db.ApplicationUsers.Where(u => u.Id == account.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.EmailConfirmed, true));
        });
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
        // Fixture-only status transition to verify public visibility. Does not implement a publication route.
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var course = await db.Courses.SingleAsync(c => c.CourseId == saved.CourseId);
            course.Status = CourseStatus.Published; course.PublishedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync(url)).StatusCode);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var course = await db.Courses.SingleAsync(c => c.CourseId == saved.CourseId);
            course.Status = CourseStatus.Draft; course.PublishedAtUtc = null; await db.SaveChangesAsync();
        });
        saved = await _factory.QueryAsync(async sp => await sp.GetRequiredService<ApplicationDbContext>()
            .Courses.AsNoTracking().SingleAsync(c => c.CourseId == saved.CourseId));
        editToken = await AntiforgeryTokenAsync(client, edit);
        using var removal = new FormUrlEncodedContent(new Dictionary<string,string>
        {
            ["__RequestVerificationToken"] = editToken, ["Title"] = saved.Title, ["Description"] = saved.Description,
            ["ShortDescription"] = "A real summary", ["Language"] = "ar", ["DescriptionIsFormatted"] = "true",
            ["CategoryId"] = categoryId.ToString(), ["Level"] = "0", ["Price"] = "0",
            ["RowVersion"] = Convert.ToBase64String(saved.RowVersion), ["RemoveThumbnail"] = "true"
        });
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync(edit, removal)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public void CourseCompletion_DescriptionNeverRendersUserHtml()
    {
        var content = EduHub.Web.Infrastructure.CourseDescriptionFormatter.Render("**Bold**\n- Item\n<script>alert(1)</script>", true);
        using var writer = new StringWriter();
        content.WriteTo(writer, System.Text.Encodings.Web.HtmlEncoder.Default);
        var html = writer.ToString();
        Assert.Contains("<strong>Bold</strong>", html); Assert.Contains("<li>Item</li>", html);
        Assert.DoesNotContain("<script>", html); Assert.Contains("&lt;script&gt;", html);
    }
    [Theory]
    [InlineData(CourseStatus.Rejected)]
    [InlineData(CourseStatus.Unpublished)]
    public async Task Non_public_course_information_and_curriculum_can_be_edited_without_history(CourseStatus status)
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(owner.Id, status);
        using var client = await SignInAsync(owner);
        var edit = $"/Instructor/Courses/Edit/{seeded.CourseId}";
        Assert.Contains("Save &amp; Submit for Admin Approval", await client.GetStringAsync(edit));
        var course = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Courses.AsNoTracking().SingleAsync(c => c.CourseId == seeded.CourseId));
        var token = await AntiforgeryTokenAsync(client, edit);
        using var response = await client.PostAsync(edit, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["Title"] = "Updated course information",
            ["Description"] = course.Description, ["CategoryId"] = course.CategoryId.ToString(),
            ["Level"] = "0", ["Price"] = "10", ["RowVersion"] = Convert.ToBase64String(course.RowVersion),
            ["intent"] = "curriculum"
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Instructor/Curriculum", response.Headers.Location?.ToString());
        var updated = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Courses.AsNoTracking().SingleAsync(c => c.CourseId == seeded.CourseId));
        Assert.Equal("Updated course information", updated.Title);
        Assert.Equal(status, updated.Status);
        var builder = await client.GetStringAsync(IndexPath(seeded.CourseId));
        Assert.Contains("Submit for Admin Approval", builder);
        using var added = await PostActionAsync(client, seeded.CourseId, "AddSection", new Dictionary<string,string> { ["title"] = "Updated curriculum" });
        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);
        Assert.Contains("Updated curriculum", await SnapshotAsync(seeded.CourseId));
    }

    [Fact]
    public async Task Unpublished_course_preserves_learning_content_when_enrollment_history_exists()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(owner.Id, CourseStatus.Published);
        var studentEmail = $"workflow-{Guid.NewGuid():N}@eduhub.test";
        var student = await _factory.CreateUserAsync(studentEmail, RoleNames.Student, confirmed: true);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            db.Enrollments.Add(new Enrollment { StudentId = student, CourseId = seeded.CourseId, Status = EnrollmentStatus.Active, EnrolledAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        using var client = await SignInAsync(owner);
        var before = await SnapshotAsync(seeded.CourseId);
        var editPath = $"/Instructor/Courses/Edit/{seeded.CourseId}";
        Assert.Contains("Unpublish to Edit", await client.GetStringAsync(editPath));
        using var unpublish = await client.PostAsync($"/Instructor/Courses/ReviewAction/{seeded.CourseId}", new FormUrlEncodedContent(new Dictionary<string,string>
        {
            ["transition"] = "unpublish", ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, editPath)
        }));
        Assert.Equal(HttpStatusCode.Redirect, unpublish.StatusCode);
        Assert.Equal(CourseStatus.Unpublished, await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Courses
            .Where(c => c.CourseId == seeded.CourseId).Select(c => c.Status).SingleAsync()));
        var edit = await client.GetStringAsync(editPath);
        Assert.Contains("Save &amp; Submit for Admin Approval", edit);
        Assert.Contains("enrollment or order history exists", edit);
        var layout = Layout((seeded.SectionB, new[] { seeded.LessonB1 }), (seeded.SectionA, new[] { seeded.LessonA1, seeded.LessonA2 }));
        using var denied = await PostLayoutAsync(client, seeded.CourseId, layout);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var deletion = await PostActionAsync(client, seeded.CourseId, "DeleteLesson", new Dictionary<string,string> { ["lessonId"] = seeded.LessonA1.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, deletion.StatusCode);
        Assert.Equal(before, await SnapshotAsync(seeded.CourseId));
        Assert.True(await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Enrollments.AnyAsync(e => e.CourseId == seeded.CourseId && e.StudentId == student && e.Status == EnrollmentStatus.Active)));
    }

    [Fact]
    public async Task Save_and_submit_preserves_edits_when_not_ready_and_submits_when_ready()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var seeded = await SeedCourseAsync(owner.Id, CourseStatus.Rejected);
        using var client = await SignInAsync(owner);
        var edit = $"/Instructor/Courses/Edit/{seeded.CourseId}";
        async Task<Course> SaveAndSubmit(string title)
        {
            var current = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Courses.AsNoTracking().SingleAsync(c => c.CourseId == seeded.CourseId));
            using var response = await client.PostAsync(edit, new FormUrlEncodedContent(new Dictionary<string,string>
            {
                ["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, edit),
                ["Title"] = title, ["Description"] = current.Description, ["CategoryId"] = current.CategoryId.ToString(),
                ["Level"] = "0", ["Price"] = "10", ["RowVersion"] = Convert.ToBase64String(current.RowVersion), ["intent"] = "submit"
            }));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            return await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Courses.AsNoTracking().SingleAsync(c => c.CourseId == seeded.CourseId));
        }
        var saved = await SaveAndSubmit("Saved before readiness");
        Assert.Equal("Saved before readiness", saved.Title);
        Assert.Equal(CourseStatus.Rejected, saved.Status);
        Assert.Contains("Changes were saved, but the course was not submitted", await client.GetStringAsync(edit));
        await AttachVideoAsync(seeded.LessonA1, VideoStatus.Ready);
        await _factory.RunAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Courses.Where(c => c.CourseId == seeded.CourseId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ThumbnailPath, "qa.jpg")));
        var submitted = await SaveAndSubmit("Ready for review");
        Assert.Equal("Ready for review", submitted.Title);
        Assert.Equal(CourseStatus.PendingApproval, submitted.Status);
        Assert.Contains("Withdraw Submission", await client.GetStringAsync(edit));
    }

}
