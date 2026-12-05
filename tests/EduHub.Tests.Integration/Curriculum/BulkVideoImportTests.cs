using System.Net;
using EduHub.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Curriculum;

public partial class MediaSecurityTests
{
    [Fact]
    public async Task Bulk_import_rejects_invalid_media_foreign_sections_and_missing_antiforgery_without_creating_lessons()
    {
        var (course, client) = await OwnerAsync();
        var (foreign, foreignClient) = await OwnerAsync();
        using var ownedBrowser = client;
        using var otherBrowser = foreignClient;
        var token = await AntiforgeryTokenAsync(client, Editor(course));

        async Task<HttpStatusCode> PostAsync(int sectionId, bool includeToken)
        {
            using var data = new MultipartFormDataContent();
            data.Add(new ByteArrayContent(Invalid), "video", "invalid.mp4");
            if (includeToken) data.Add(new StringContent(token), "__RequestVerificationToken");
            using var response = await client.PostAsync(
                $"/Instructor/LessonMedia/Import?courseId={course.CourseId}&sectionId={sectionId}", data);
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(course.SectionA, false));
        Assert.Equal(HttpStatusCode.NotFound, await PostAsync(foreign.SectionA, true));
        Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(course.SectionA, true));
        Assert.Equal(2, await _factory.QueryAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Lessons
            .CountAsync(l => l.SectionId == course.SectionA)));
    }

    [Fact]
    public async Task Removing_video_cleans_up_the_detached_media_after_commit()
    {
        var (course, client) = await OwnerAsync();
        using var browser = client;
        var blob = await SeedReadyVideoAsync(course);
        using var response = await RemoveAsync(client, course, "LessonMedia");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Null(await VideoKeyAsync(course));
        Assert.Contains(_factory.Media.Deleted, item => item.Blob == blob);
    }
}
