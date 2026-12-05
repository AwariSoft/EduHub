using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Storage;
using EduHub.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduHub.Services.Media;

public sealed class StudentPlaybackService(ApplicationDbContext db, IMediaStorage storage,
    IOptions<MediaOptions> options, IClock clock)
{
    public async Task<Uri?> GetResourceAsync(int studentId, int courseId, int lessonId, int id, CancellationToken ct)
    {
        var blob = await db.LessonResources.Where(r => r.Id == id && r.LessonId == lessonId && r.Lesson.Section.CourseId == courseId
            && db.Enrollments.Any(e => e.CourseId == courseId && e.StudentId == studentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed)))
            .Select(r => r.BlobName).SingleOrDefaultAsync(ct);
        if (blob == null) return null;
        var now = new DateTimeOffset(clock.UtcNow);
        return storage.CreateReadUri(options.Value.VideosContainer, blob, now.AddMinutes(-1), now.AddMinutes(5));
    }

    public async Task<Uri?> GetVideoAsync(int studentId, int courseId, int lessonId, CancellationToken ct, bool poster = false)
    {
        var blob = await db.VideoAssets.AsNoTracking()
            .Where(asset => asset.LessonId == lessonId && asset.Status == VideoStatus.Ready
                && asset.Lesson.Section.CourseId == courseId && !asset.Lesson.Section.Course.IsDeleted
                && db.Enrollments.Any(e => e.CourseId == courseId && e.StudentId == studentId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed)))
            .Select(asset => poster ? asset.PosterBlobName : asset.VideoBlobName)
            .SingleOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(blob)) return null;
        var window = PlaybackWindow.For(clock.UtcNow, options.Value.PlaybackBucketMinutes);
        return storage.CreateReadUri(options.Value.VideosContainer, blob, window.StartsAtUtc, window.ExpiresAtUtc);
    }
}
