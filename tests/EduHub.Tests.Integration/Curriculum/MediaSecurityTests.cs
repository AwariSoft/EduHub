using System.Net;
using System.Text.RegularExpressions;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Data.Storage;
using Microsoft.Extensions.Options;
using EduHub.Tests.Integration.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Curriculum;

/// <summary>
/// Media security tests using isolated SQL Server and opt-in in-memory blob storage.
/// </summary>
public partial class MediaSecurityTests : IClassFixture<EduHubWebFactory>
{
    private static readonly Uri Origin = new("https://localhost");
    private const string LoginPath = "/Account/Login";
    private readonly EduHubWebFactory _factory;

    public MediaSecurityTests(EduHubWebFactory factory)
    {
        _factory = factory;
        _factory.Media.EnableRoundTrip = true;
    }

    // Course layout used by most tests: section A holds A1, A2; section B holds B1.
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


    private static string Route(string controller, string action, Seeded s, int? lessonId = null, int? id = null) =>
        $"/Instructor/{controller}/{action}?courseId={s.CourseId}&lessonId={lessonId ?? s.LessonA1}" + (id.HasValue ? $"&id={id.Value}" : "");

    private static string Editor(Seeded s) => Route("Curriculum", "EditLesson", s);
    private static readonly byte[] Pdf = System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n% test attachment\n%%EOF\n");
    private static readonly byte[] Invalid = "not-a-media-file"u8.ToArray();

    private async Task<(Seeded Seed, HttpClient Client)> OwnerAsync(CourseStatus status = CourseStatus.Draft)
    {
        var account = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        return (await SeedCourseAsync(account.Id, status), await SignInAsync(account));
    }

    private async Task<HttpResponseMessage> UploadAsync(HttpClient client, Seeded s, string controller,
        string name, byte[] bytes, bool token = true, Seeded? tokenSeed = null, int? lessonId = null)
    {
        using var body = new MultipartFormDataContent();
        if (token) body.Add(new StringContent(await AntiforgeryTokenAsync(client, Editor(tokenSeed ?? s))), "__RequestVerificationToken");
        body.Add(new ByteArrayContent(bytes), controller == "LessonMedia" ? "video" : "resources", name);
        return await client.PostAsync(Route(controller, "Upload", s, lessonId), body);
    }

    private async Task<HttpResponseMessage> RemoveAsync(HttpClient client, Seeded s, string controller,
        int? id = null, bool token = true, Seeded? tokenSeed = null)
    {
        var fields = new Dictionary<string, string>();
        if (token) fields["__RequestVerificationToken"] = await AntiforgeryTokenAsync(client, Editor(tokenSeed ?? s));
        return await client.PostAsync(Route(controller, "Remove", s, id: id), new FormUrlEncodedContent(fields));
    }

    private Task<List<LessonResource>> ResourcesAsync(Seeded s) => _factory.QueryAsync(async sp =>
        await sp.GetRequiredService<ApplicationDbContext>().LessonResources.AsNoTracking()
            .Where(x => x.LessonId == s.LessonA1).OrderBy(x => x.Id).ToListAsync());

    private async Task<int> AttachResourceAsync(HttpClient client, Seeded s)
    {
        using var result = await UploadAsync(client, s, "LessonResources", "practice.pdf", Pdf);
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        return Assert.Single(await ResourcesAsync(s)).Id;
    }

    private async Task<string> SeedReadyVideoAsync(Seeded s)
    {
        var blob = $"{Guid.NewGuid():N}.mp4";
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllBytesAsync(path, "fake video bytes for access-control testing"u8.ToArray());
            await _factory.RunAsync(async sp =>
            {
                var db = sp.GetRequiredService<ApplicationDbContext>();
                var opts = sp.GetRequiredService<IOptions<MediaOptions>>().Value;
                await _factory.Media.UploadFileAsync(opts.VideosContainer, blob, path, "video/mp4");
                var now = DateTime.UtcNow;
                db.VideoAssets.Add(new VideoAsset
                {
                    LessonId = s.LessonA1, Status = VideoStatus.Ready,
                    UploadBlobName = $"{Guid.NewGuid():N}.unused", VideoBlobName = blob,
                    PosterBlobName = $"{Guid.NewGuid():N}.jpg", SourceContentType = "video/mp4",
                    ExpectedSizeBytes = 1024, SourceSizeBytes = 1024, DurationSeconds = 34,
                    UploadExpiresAtUtc = now, CreatedAtUtc = now, UpdatedAtUtc = now
                });
                var lesson = await db.Lessons.SingleAsync(x => x.LessonId == s.LessonA1);
                lesson.DurationSeconds = 34;
                lesson.VideoUrl = null;
                await db.SaveChangesAsync();
            });
        }
        finally { File.Delete(path); }
        return blob;
    }

    private Task<string?> VideoKeyAsync(Seeded s) => _factory.QueryAsync(async sp =>
        await sp.GetRequiredService<ApplicationDbContext>().VideoAssets.AsNoTracking()
            .Where(x => x.LessonId == s.LessonA1).Select(x => x.VideoBlobName).SingleOrDefaultAsync());

    [Fact]
    public async Task Learning_persists_private_notes_bookmarks_resume_and_one_completion()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var course = await SeedCourseAsync(instructor.Id, CourseStatus.Published);
        await SeedReadyVideoAsync(course);
        var email = $"learn-{Guid.NewGuid():N}@eduhub.test";
        var student = await _factory.CreateUserAsync(email, RoleNames.Student, true);
        using var client = await SignInAsync(new Account(student, email));
        var query = $"?courseId={course.CourseId}&lessonId={course.LessonA1}";
        var page = "/Student/Learning/Course" + query;
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(page)).StatusCode);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            db.Enrollments.Add(new Enrollment { StudentId = student, CourseId = course.CourseId, EnrolledAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        var token = await AntiforgeryTokenAsync(client, page);
        async Task<HttpResponseMessage> Post(string action, params (string Key, string Value)[] values)
        {
            var fields = values.ToDictionary(x => x.Key, x => x.Value);
            fields.Add("__RequestVerificationToken", token);
            return await client.PostAsync("/Student/Learning/" + action + query, new FormUrlEncodedContent(fields));
        }
        Assert.Equal(HttpStatusCode.Redirect, (await Post("Bookmark", ("bookmarked", "true"))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Post("Note", ("position", "2"), ("body", "A private note"))).StatusCode);
        var html = await client.GetStringAsync(page);
        Assert.Contains("Remove bookmark", html);
        Assert.Contains("A private note", html);
        var id = await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Set<StudentLessonNote>()
            .Where(n => n.LessonId == course.LessonA1).Select(n => n.Id).SingleAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await Post("Note", ("noteId", id.ToString()), ("body", "Edited"))).StatusCode);
        Assert.Contains("Edited", await client.GetStringAsync(page));
        Assert.Equal(HttpStatusCode.Redirect, (await Post("Note", ("noteId", id.ToString()), ("delete", "true"))).StatusCode);
        Assert.DoesNotContain("Edited", await client.GetStringAsync(page));
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("Progress", ("position", "900"))).StatusCode);
        Assert.Contains("\"complete\":false", await (await Post("Progress", ("position", "34"))).Content.ReadAsStringAsync());
        await Post("Progress", ("position", "0"), ("start", "true"));
        // Advance the stored heartbeat clock to exercise valid elapsed playback without sleeping.
        await _factory.RunAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Set<StudentLessonState>()
            .Where(x => x.LessonId == course.LessonA1).ExecuteUpdateAsync(u => u.SetProperty(x => x.LastPlaybackUtc, DateTime.UtcNow.AddSeconds(-34))));
        Assert.Contains("\"percent\":33", await (await Post("Progress", ("position", "32"))).Content.ReadAsStringAsync());
        Assert.Contains("\"complete\":true", await (await Post("Progress", ("position", "32"))).Content.ReadAsStringAsync());
        Assert.Contains("data-position=\"32\"", await client.GetStringAsync(page));
        Assert.Equal(1, await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Notifications
            .CountAsync(n => n.UserId == student && n.Type == NotificationType.LessonCompleted)));
    }

    [Fact]
    public async Task Student_video_requires_current_enrollment_and_signs_only_the_processed_lesson()
    {
        var instructor = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var course = await SeedCourseAsync(instructor.Id, CourseStatus.Published);
        var blob = await SeedReadyVideoAsync(course);
        var email = $"viewer-{Guid.NewGuid():N}@eduhub.test";
        var student = await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        using var client = await SignInAsync(new Account(student, email));
        var route = $"/Student/Learning/Video?courseId={course.CourseId}&lessonId={course.LessonA1}";
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(route)).StatusCode);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            db.Enrollments.Add(new Enrollment { StudentId = student, CourseId = course.CourseId,
                EnrolledAtUtc = DateTime.UtcNow, Status = EnrollmentStatus.Active });
            await db.SaveChangesAsync();
        });
        using var response = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.EndsWith("/videos/" + blob, response.Headers.Location!.AbsolutePath);
        Assert.Equal("r", Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(response.Headers.Location.Query)["sp"].ToString());
        await _factory.RunAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Enrollments
            .Where(e => e.StudentId == student && e.CourseId == course.CourseId)
            .ExecuteUpdateAsync(update => update
                .SetProperty(e => e.Status, EnrollmentStatus.Revoked)
                .SetProperty(e => e.RevokedAtUtc, DateTime.UtcNow)));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(route)).StatusCode);
    }

    private static void Denied(HttpResponseMessage response, string destination)
    {
        Assert.True(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ||
            (response.StatusCode == HttpStatusCode.Redirect &&
             response.Headers.Location?.ToString().Contains(destination, StringComparison.OrdinalIgnoreCase) == true),
            $"Expected authentication/authorization denial; got {(int)response.StatusCode} {response.Headers.Location}");
    }

    [Fact]
    public async Task Anonymous_and_student_cannot_read_instructor_media_even_for_free_preview()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var resource = await AttachResourceAsync(owner, s);
        await SeedReadyVideoAsync(s);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            (await db.Lessons.SingleAsync(x => x.LessonId == s.LessonA1)).IsFreePreview = true;
            await db.SaveChangesAsync();
        });
        using var anonymous = NewClient();
        var email = $"media-student-{Guid.NewGuid():N}@eduhub.test";
        var id = await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        using var student = await SignInAsync(new Account(id, email));
        foreach (var url in new[] { Route("LessonMedia", "Play", s), Route("LessonResources", "Download", s, id: resource) })
        {
            using var a = await anonymous.GetAsync(url); Denied(a, "Login");
            using var b = await student.GetAsync(url); Denied(b, "AccessDenied");
        }
    }

    [Fact]
    public async Task Cross_instructor_reads_and_mutations_do_not_change_media()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var (other, intruder) = await OwnerAsync(); using var stranger = intruder;
        var resource = await AttachResourceAsync(owner, s);
        var video = await SeedReadyVideoAsync(s);
        using var play = await intruder.GetAsync(Route("LessonMedia", "Play", s));
        using var download = await intruder.GetAsync(Route("LessonResources", "Download", s, id: resource));
        using var vu = await UploadAsync(intruder, s, "LessonMedia", "bad.mp4", Invalid, tokenSeed: other);
        using var ru = await UploadAsync(intruder, s, "LessonResources", "practice.pdf", Pdf, tokenSeed: other);
        using var vr = await RemoveAsync(intruder, s, "LessonMedia", tokenSeed: other);
        using var rr = await RemoveAsync(intruder, s, "LessonResources", resource, tokenSeed: other);
        foreach (var r in new[] { play, download, vu, ru, vr, rr }) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal(video, await VideoKeyAsync(s));
        Assert.Equal(resource, Assert.Single(await ResourcesAsync(s)).Id);
    }

    [Theory]
    [InlineData("LessonMedia")]
    [InlineData("LessonResources")]
    public async Task Mutation_without_antiforgery_token_is_rejected(string controller)
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var resource = await AttachResourceAsync(owner, s);
        var video = await SeedReadyVideoAsync(s);
        using var upload = await UploadAsync(owner, s, controller, "practice.pdf", Pdf, token: false);
        using var remove = await RemoveAsync(owner, s, controller, resource, token: false);
        Assert.Equal(HttpStatusCode.BadRequest, upload.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, remove.StatusCode);
        Assert.Equal(video, await VideoKeyAsync(s));
        Assert.Equal(resource, Assert.Single(await ResourcesAsync(s)).Id);
    }

    [Theory]
    [InlineData("bad.exe")]
    [InlineData("bad.mp4")]
    [InlineData("bad.webm")]
    public async Task Invalid_video_replacement_preserves_existing_asset(string filename)
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var video = await SeedReadyVideoAsync(s);
        var count = _factory.Media.StoredCount;
        using var result = await UploadAsync(owner, s, "LessonMedia", filename, Invalid);
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.Equal(video, await VideoKeyAsync(s));
        Assert.Equal(count, _factory.Media.StoredCount);
        using var play = await owner.GetAsync(Route("LessonMedia", "Play", s));
        Assert.Equal(HttpStatusCode.OK, play.StatusCode);
        Assert.Equal("video/mp4", play.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("bad.exe")]
    [InlineData("bad.pdf")]
    [InlineData("bad.docx")]
    [InlineData("bad.pptx")]
    [InlineData("bad.zip")]
    public async Task Invalid_resources_do_not_create_rows_or_blobs(string filename)
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var count = _factory.Media.StoredCount;
        using var result = await UploadAsync(owner, s, "LessonResources", filename, Invalid);
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.Empty(await ResourcesAsync(s));
        Assert.Equal(count, _factory.Media.StoredCount);
    }

    [Fact]
    public async Task Oversized_resource_rejected_without_storing_bytes()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var bytes = new byte[25 * 1024 * 1024 + 1]; Pdf.CopyTo(bytes, 0);
        var count = _factory.Media.StoredCount;
        using var result = await UploadAsync(owner, s, "LessonResources", "too-big.pdf", bytes);
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.Empty(await ResourcesAsync(s));
        Assert.Equal(count, _factory.Media.StoredCount);
    }

    [Fact]
    public async Task Resource_round_trip_and_removal_revoke_access()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var id = await AttachResourceAsync(owner, s);
        using var downloaded = await owner.GetAsync(Route("LessonResources", "Download", s, id: id));
        Assert.Equal(HttpStatusCode.OK, downloaded.StatusCode);
        Assert.Equal("application/octet-stream", downloaded.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", downloaded.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(Pdf, await downloaded.Content.ReadAsByteArrayAsync());
        Assert.True(downloaded.Headers.TryGetValues("X-Content-Type-Options", out var values));
        Assert.Contains("nosniff", values!);
        using var removed = await RemoveAsync(owner, s, "LessonResources", id);
        Assert.Equal(HttpStatusCode.Redirect, removed.StatusCode);
        Assert.Empty(await ResourcesAsync(s));
        using var missing = await owner.GetAsync(Route("LessonResources", "Download", s, id: id));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Soft_deleted_course_hides_resources_and_video()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var id = await AttachResourceAsync(owner, s);
        await SeedReadyVideoAsync(s);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            (await db.Courses.SingleAsync(x => x.CourseId == s.CourseId)).IsDeleted = true;
            await db.SaveChangesAsync();
        });
        Assert.Empty(await ResourcesAsync(s));
        using var download = await owner.GetAsync(Route("LessonResources", "Download", s, id: id));
        using var play = await owner.GetAsync(Route("LessonMedia", "Play", s));
        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, play.StatusCode);
        Assert.True(await _factory.QueryAsync(async sp => await sp.GetRequiredService<ApplicationDbContext>()
            .LessonResources.IgnoreQueryFilters().AnyAsync(x => x.Id == id)));
    }

    [Fact]
    public async Task Lesson_from_different_course_cannot_be_used_in_upload_or_download()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var (other, otherOwner) = await OwnerAsync(); using var ownedOther = otherOwner;
        var id = await AttachResourceAsync(otherOwner, other);
        using var upload = await UploadAsync(owner, s, "LessonResources", "practice.pdf", Pdf, lessonId: other.LessonA1);
        using var download = await owner.GetAsync(Route("LessonResources", "Download", s, lessonId: other.LessonA1, id: id));
        Assert.Equal(HttpStatusCode.NotFound, upload.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
        Assert.Empty(await ResourcesAsync(s));
    }

    [Fact]
    public async Task Resource_count_limit_is_enforced_before_upload()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            for (var i = 0; i < 20; i++) db.LessonResources.Add(new LessonResource
            {
                LessonId = s.LessonA1, FileName = $"file-{i}.pdf", BlobName = $"resources/{Guid.NewGuid():N}.pdf",
                SizeBytes = 10, CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        });
        var count = _factory.Media.StoredCount;
        using var result = await UploadAsync(owner, s, "LessonResources", "extra.pdf", Pdf);
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.Equal(20, (await ResourcesAsync(s)).Count);
        Assert.Equal(count, _factory.Media.StoredCount);
    }

    [Fact]
    public async Task Oversized_video_rejected_without_replacing_existing_asset()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var key = await SeedReadyVideoAsync(s);
        var count = _factory.Media.StoredCount;
        var bytes = new byte[100 * 1024 * 1024 + 1];
        using var response = await UploadAsync(owner, s, "LessonMedia", "too-big.mp4", bytes);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(key, await VideoKeyAsync(s));
        Assert.Equal(count, _factory.Media.StoredCount);
    }

    [Fact]
    public async Task Invalid_resource_in_batch_prevents_partial_attachment()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        var count = _factory.Media.StoredCount;
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(await AntiforgeryTokenAsync(owner, Editor(s))), "__RequestVerificationToken");
        form.Add(new ByteArrayContent(Pdf), "resources", "valid-signature.pdf");
        form.Add(new ByteArrayContent(Invalid), "resources", "invalid.pdf");
        using var response = await owner.PostAsync(Route("LessonResources", "Upload", s), form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(await ResourcesAsync(s));
        Assert.Equal(count, _factory.Media.StoredCount);
    }

    [Fact]
    public async Task Video_removal_revokes_playback_without_removing_resources()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        await SeedReadyVideoAsync(s);
        var id = await AttachResourceAsync(owner, s);
        using var removed = await RemoveAsync(owner, s, "LessonMedia");
        Assert.Equal(HttpStatusCode.Redirect, removed.StatusCode);
        Assert.Null(await VideoKeyAsync(s));
        using var play = await owner.GetAsync(Route("LessonMedia", "Play", s));
        Assert.Equal(HttpStatusCode.NotFound, play.StatusCode);
        Assert.Equal(id, Assert.Single(await ResourcesAsync(s)).Id);
    }

    [Fact]
    public async Task Actual_rendered_media_forms_each_have_antiforgery_tokens()
    {
        var (s, owner) = await OwnerAsync(); using var owned = owner;
        await AttachResourceAsync(owner, s);
        await SeedReadyVideoAsync(s);
        var html = await owner.GetStringAsync(Editor(s));
        foreach (var formId in new[] { "lesson-video-upload", "lesson-video-remove", "resource-upload" })
        {
            var match = Regex.Match(html, "<form\\b[^>]*\\bid=\"" + Regex.Escape(formId) + "\"[^>]*>.*?</form>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            Assert.True(match.Success, $"Missing form: {formId}");
            Assert.Contains("name=\"__RequestVerificationToken\"", match.Value);
        }
    }
}
