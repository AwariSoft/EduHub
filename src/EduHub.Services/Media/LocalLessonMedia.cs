using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Storage;
using EduHub.Services.Courses;
using EduHub.Services.Curriculum;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace EduHub.Services.Media;

public sealed class LocalLessonMedia(ApplicationDbContext db, ICourseService courses,
    ICurriculumService curriculum, IMediaStorage storage, IOptions<MediaOptions> options, ILogger<LocalLessonMedia> logger)
{
    public const long MaxBytes = 100L * 1024 * 1024;
    private const int MaxSeconds = 600;
    private static readonly SemaphoreSlim EncodeGate = new(1, 1);
    private MediaOptions Config => options.Value;

    private async Task<Lesson> Owned(int owner, int courseId, int lessonId, bool draft, CancellationToken ct)
    {
        var course = await courses.GetOwnedAsync(owner, courseId, ct);
        if (draft && !course.CanEditContent) throw new ForbiddenException("Videos can only change in editable courses without enrollment or order history.");
        return await db.Lessons.SingleOrDefaultAsync(x => x.LessonId == lessonId && x.Section.CourseId == courseId, ct)
            ?? throw new NotFoundException();
    }

    public async Task<VideoAsset?> GetAsync(int owner, int courseId, int lessonId, CancellationToken ct)
    {
        await Owned(owner, courseId, lessonId, false, ct);
        return await db.VideoAssets.AsNoTracking().SingleOrDefaultAsync(x => x.LessonId == lessonId, ct);
    }

    public Task UploadAsync(int owner, int courseId, int lessonId, Stream input, long length, string extension, CancellationToken ct)
        => ProcessAsync(owner, courseId, lessonId, null, null, input, length, extension, ct);

    public Task<int> ImportAsync(int owner, int courseId, int sectionId, string title, Stream input, long length, string extension, CancellationToken ct)
        => ProcessAsync(owner, courseId, null, sectionId, title, input, length, extension, ct);

    private async Task<int> ProcessAsync(int owner, int courseId, int? lessonId, int? sectionId, string? title,
        Stream input, long length, string extension, CancellationToken ct)
    {
        if (lessonId.HasValue) await Owned(owner, courseId, lessonId.Value, true, ct);
        else
        {
            var course = await courses.GetOwnedAsync(owner, courseId, ct);
            if (!course.CanEditContent) throw new ForbiddenException("Bulk import requires an editable course without enrollment or order history.");
            if (!await db.Sections.AnyAsync(s => s.SectionId == sectionId && s.CourseId == courseId, ct))
                throw new NotFoundException();
        }
        var type = extension.ToLowerInvariant() switch { ".mp4" or ".mov" => VideoRules.Mp4, ".webm" => VideoRules.WebM, _ => null };
        if (type is null || length < 8 || length > Math.Min(MaxBytes, Config.MaxUploadBytes))
            throw new ValidationException("Select an MP4, MOV or WebM video up to 100 MB.");
        if (!await EncodeGate.WaitAsync(0, ct)) throw new ValidationException("Another video is processing. Try again shortly.");
        var dir = Path.Combine(Path.GetTempPath(), "eduhub-media-" + Guid.NewGuid().ToString("N"));
        var attempt = VideoRules.NewBlobName(".unused");
        string? videoName = null, posterName = null, previousVideo = null, previousPoster = null;
        var commitStarted = false;
        try
        {
            Directory.CreateDirectory(dir);
            var raw = Path.Combine(dir, "input" + extension.ToLowerInvariant());
            var output = Path.Combine(dir, "output.mp4");
            var poster = Path.Combine(dir, "poster.jpg");
            await using (var file = File.Create(raw)) { await input.CopyToAsync(file, ct); }
            if (new FileInfo(raw).Length != length) throw new ValidationException("Incomplete upload.");
            var head = new byte[8];
            await using (var file = File.OpenRead(raw)) { await file.ReadExactlyAsync(head, ct); }
            if (!VideoRules.MatchesContent(type, head)) throw new ValidationException("Video signature is invalid.");
            if (lessonId.HasValue) await RecordProcessingAsync(owner, courseId, lessonId.Value, attempt, type, length, ct);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromMinutes(5));
            var token = limit.Token;
            var duration = await Probe(raw, token);
            await Run("ffmpeg", ["-nostdin", "-v", "error", "-y", "-protocol_whitelist", "file", "-i", raw,
                "-map", "0:v:0", "-map", "0:a:0?", "-sn", "-dn", "-vf", "scale=1280:720:force_original_aspect_ratio=decrease:force_divisible_by=2",
                "-c:v", "libx264", "-preset", "fast", "-pix_fmt", "yuv420p", "-c:a", "aac", "-movflags", "+faststart", "-fs", "209715200", output], token);
            var encodedDuration = await Probe(output, token);
            if (Math.Abs(encodedDuration - duration) > 2) throw new ValidationException("Encoded video is incomplete.");
            await Run("ffmpeg", ["-nostdin", "-v", "error", "-y", "-protocol_whitelist", "file", "-i", output, "-frames:v", "1", poster], token);
            videoName = VideoRules.NewBlobName(".mp4");
            posterName = VideoRules.NewBlobName(".jpg");
            await storage.UploadFileAsync(Config.VideosContainer, videoName, output, "video/mp4", token);
            await storage.UploadFileAsync(Config.VideosContainer, posterName, poster, "image/jpeg", token);
            // Recheck ownership and draft status after the long-running encode; never overwrite an existing blob.
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            await LockCourseAsync(courseId, token);
            var seconds = (int)Math.Ceiling(encodedDuration);
            var targetId = lessonId ?? await curriculum.AddLessonAsync(owner, courseId, sectionId!.Value,
                new LessonRequest(title!, null, seconds, false, null), token);
            var lesson = await Owned(owner, courseId, targetId, true, token);
            var asset = await db.VideoAssets.SingleOrDefaultAsync(x => x.LessonId == targetId, token);
            var now = DateTime.UtcNow;
            if (asset is null) { asset = new VideoAsset { LessonId = targetId, CreatedAtUtc = now }; db.VideoAssets.Add(asset); }
            if (asset.Status == VideoStatus.Processing && asset.UploadBlobName != attempt)
                throw new ValidationException("A newer upload has started. Reload and try again.");
            previousVideo = asset.VideoBlobName;
            previousPoster = asset.PosterBlobName;
            asset.Status = VideoStatus.Ready;
            asset.UploadBlobName = attempt;
            asset.VideoBlobName = videoName;
            asset.PosterBlobName = posterName;
            asset.SourceContentType = type;
            asset.ExpectedSizeBytes = length;
            asset.SourceSizeBytes = length;
            asset.DurationSeconds = seconds;
            asset.Attempts = 1;
            asset.LastError = null;
            asset.UploadExpiresAtUtc = now;
            asset.UpdatedAtUtc = now;
            lesson.DurationSeconds = asset.DurationSeconds.Value;
            lesson.VideoUrl = null;
            await db.SaveChangesAsync(token);
            commitStarted = true;
            await tx.CommitAsync(CancellationToken.None);
            await DeleteUnusedAsync(previousVideo, previousPoster);
            return targetId;
        }
        catch (Exception ex)
        {
            if (!commitStarted)
            {
                if (lessonId.HasValue) await RecordFailureAsync(lessonId.Value, attempt);
                await DeleteUnusedAsync(videoName, posterName);
            }
            if (ex is OperationCanceledException && !ct.IsCancellationRequested)
                throw new ValidationException("Video processing timed out. Use a shorter video.");
            throw;
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (IOException ex) { logger.LogWarning(ex, "Temporary video cleanup failed."); } catch (UnauthorizedAccessException ex) { logger.LogWarning(ex, "Temporary video cleanup failed."); }
            EncodeGate.Release();
        }
    }

    private async Task LockCourseAsync(int courseId, CancellationToken ct) =>
        await db.Courses.FromSqlInterpolated($"SELECT * FROM dbo.Course WITH (UPDLOCK,HOLDLOCK) WHERE CourseId={courseId}").AnyAsync(ct);

    private async Task RecordProcessingAsync(int owner, int courseId, int lessonId, string attempt, string type, long length, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockCourseAsync(courseId, ct);
        await Owned(owner, courseId, lessonId, true, ct);
        var asset = await db.VideoAssets.SingleOrDefaultAsync(x => x.LessonId == lessonId, ct);
        if (asset?.Status != VideoStatus.Ready)
        {
            var now = DateTime.UtcNow;
            if (asset?.Status == VideoStatus.Processing && asset.UploadExpiresAtUtc > now)
                throw new ValidationException("This lesson already has a video processing.");
            asset ??= db.VideoAssets.Add(new VideoAsset { LessonId = lessonId, CreatedAtUtc = now }).Entity;
            asset.Status = VideoStatus.Processing;
            asset.UploadBlobName = attempt;
            asset.SourceContentType = type;
            asset.ExpectedSizeBytes = length;
            asset.UpdatedAtUtc = now;
            asset.UploadExpiresAtUtc = now.AddMinutes(6);
            asset.LastError = null;
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
    }

    private async Task RecordFailureAsync(int lessonId, string attempt)
    {
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await db.VideoAssets.Where(v => v.LessonId == lessonId && v.UploadBlobName == attempt && v.Status == VideoStatus.Processing)
                .ExecuteUpdateAsync(u => u.SetProperty(v => v.Status, VideoStatus.Failed)
                    .SetProperty(v => v.UpdatedAtUtc, DateTime.UtcNow)
                    .SetProperty(v => v.LastError, "Processing did not finish. Upload the source again."), limit.Token);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Could not record failed lesson video processing."); }
    }

    private async Task DeleteUnusedAsync(params string?[] names)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        foreach (var name in names.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct())
        {
            try
            {
                if (!await db.VideoAssets.IgnoreQueryFilters().AnyAsync(v => v.VideoBlobName == name || v.PosterBlobName == name, limit.Token))
                    await storage.DeleteAsync(Config.VideosContainer, name!, limit.Token);
            }
            catch (Exception ex) { logger.LogWarning(ex, "Could not remove an unreferenced lesson media object."); }
        }
    }

    public async Task RemoveAsync(int owner, int courseId, int lessonId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockCourseAsync(courseId, ct);
        await Owned(owner, courseId, lessonId, true, ct);
        var asset = await db.VideoAssets.SingleOrDefaultAsync(x => x.LessonId == lessonId, ct);
        if (asset is not null) { db.VideoAssets.Remove(asset); await db.SaveChangesAsync(ct); }
        await tx.CommitAsync(ct);
        await DeleteUnusedAsync(asset?.VideoBlobName, asset?.PosterBlobName);
    }

    public async Task<Stream> OpenAsync(int owner, int courseId, int lessonId, CancellationToken ct, bool poster = false)
    {
        var asset = await GetAsync(owner, courseId, lessonId, ct);
        var blob = poster ? asset?.PosterBlobName : asset?.VideoBlobName;
        if (asset?.Status != VideoStatus.Ready || string.IsNullOrEmpty(blob)) throw new NotFoundException();
        return await OpenBlobAsync(blob, ct);
    }

    // Only the Admin review endpoint calls this method. Match both IDs even for reviewers.
    public async Task<Stream> OpenForReviewAsync(int courseId, int lessonId, CancellationToken ct)
    {
        var blob = await db.VideoAssets.AsNoTracking()
            .Where(v => v.LessonId == lessonId && v.Lesson.Section.CourseId == courseId && v.Status == VideoStatus.Ready)
            .Select(v => v.VideoBlobName).SingleOrDefaultAsync(ct);
        if (string.IsNullOrEmpty(blob)) throw new NotFoundException();
        return await OpenBlobAsync(blob, ct);
    }

    private async Task<Stream> OpenBlobAsync(string blob, CancellationToken ct)
    {
        var path = Path.Combine(Path.GetTempPath(), "eduhub-play-" + Guid.NewGuid().ToString("N") + ".mp4");
        try
        {
            await storage.DownloadToFileAsync(Config.VideosContainer, blob, path, ct);
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        }
        catch { if (File.Exists(path)) File.Delete(path); throw; }
    }

    private async Task<double> Probe(string path, CancellationToken ct)
    {
        var result = await Run("ffprobe", ["-v", "error", "-protocol_whitelist", "file", "-select_streams", "v:0", "-show_entries", "stream=codec_type,width,height:format=duration", "-of", "json", path], ct);
        using var json = JsonDocument.Parse(result);
        var root = json.RootElement;
        if (!root.TryGetProperty("streams", out var streams) || streams.GetArrayLength() == 0 ||
            !streams[0].TryGetProperty("width", out var w) || !streams[0].TryGetProperty("height", out var h) ||
            w.GetInt32() < 1 || h.GetInt32() < 1 || w.GetInt32() > 3840 || h.GetInt32() > 2160 ||
            !root.TryGetProperty("format", out var format) || !format.TryGetProperty("duration", out var d) ||
            !double.TryParse(d.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ||
            !double.IsFinite(seconds) || seconds < 1 || seconds > MaxSeconds)
            throw new ValidationException("Video must contain a valid video stream, be 1–600 seconds long and no larger than 3840×2160.");
        return seconds;
    }

    private async Task<string> Run(string tool, string[] args, CancellationToken ct)
    {
        var executable = string.IsNullOrWhiteSpace(Config.FfmpegPath) ? tool : Path.Combine(Config.FfmpegPath, tool + (OperatingSystem.IsWindows() ? ".exe" : ""));
        var psi = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        using var p = Process.Start(psi) ?? throw new ValidationException("Video processor could not start.");
        var stdout = p.StandardOutput.ReadToEndAsync(ct);
        var stderr = p.StandardError.ReadToEndAsync(ct);
        try { await p.WaitForExitAsync(ct); await stderr; var output = await stdout; if (p.ExitCode != 0) throw new ValidationException("Video processing failed. Check the file format and try again."); return output; }
        finally { if (!p.HasExited) { try { p.Kill(entireProcessTree: true); await p.WaitForExitAsync(); } catch (InvalidOperationException) { } } }
    }
}
