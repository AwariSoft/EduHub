using System.ComponentModel.DataAnnotations;
using System.Data;
using System.IO.Compression;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Storage;
using EduHub.Services.Abstractions;
using EduHub.Services.Courses;
using EduHub.Services.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduHub.Web.Areas.Instructor.Controllers;

public sealed class LessonResourcesController(ApplicationDbContext db, ICourseService courses,
    ICurrentUser me, IMediaStorage storage, IOptions<MediaOptions> options,
    IWebHostEnvironment environment, ILogger<LessonResourcesController> logger) : InstructorAreaController
{
    private const long MaxBytes = 25L * 1024 * 1024;
    private string Container => options.Value.VideosContainer;
    private async Task Check(int courseId, int lessonId, bool draft, CancellationToken ct)
    {
        if (draft && db.Database.CurrentTransaction is not null &&
            !await db.Courses.FromSqlInterpolated($"SELECT * FROM dbo.Course WITH (UPDLOCK,HOLDLOCK) WHERE CourseId={courseId} AND InstructorProfileId={me.UserId!.Value}").AnyAsync(ct))
            throw new NotFoundException();
        var course = await courses.GetOwnedAsync(me.UserId!.Value, courseId, ct);
        if (draft && !course.CanEditContent) throw new ForbiddenException("Resources can only change in editable courses without enrollment or order history.");
        if (!await db.Lessons.AnyAsync(x => x.LessonId == lessonId && x.Section.CourseId == courseId, ct)) throw new NotFoundException();
    }
    private IActionResult Back(int courseId, int lessonId) => RedirectToAction("EditLesson", "Curriculum", new { courseId, lessonId });
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(110L * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 110L * 1024 * 1024)]
    public async Task<IActionResult> Upload(int courseId, int lessonId, List<IFormFile>? resources, CancellationToken ct)
    {
        if (!environment.IsDevelopment()) return NotFound();
        var staged = new List<(string Path, string Name, string Blob, long Size)>();
        try
        {
            await Check(courseId, lessonId, true, ct);
            if (resources is null || resources.Count is < 1 or > 4) throw new ValidationException("Select 1 to 4 resources.");
            if (await db.LessonResources.CountAsync(x => x.LessonId == lessonId, ct) + resources.Count > 20) throw new ValidationException("Maximum 20 resources per lesson.");
            foreach (var resource in resources)
            {
                if (resource.Length < 5 || resource.Length > MaxBytes) throw new ValidationException("Each resource must be up to 25 MB.");
                var name = Path.GetFileName(resource.FileName.Replace('\\', '/'));
                var ext = Path.GetExtension(name).ToLowerInvariant();
                if (name.Length > 255 || name.Any(char.IsControl) || ext is not (".pdf" or ".docx" or ".pptx" or ".zip")) throw new ValidationException("Select PDF, DOCX, PPTX or ZIP files.");
                var path = Path.Combine(Path.GetTempPath(), "eduhub-resource-" + Guid.NewGuid().ToString("N"));
                staged.Add((path, name, "resources/" + Guid.NewGuid().ToString("N") + ext, resource.Length));
                await using (var file = System.IO.File.Create(path)) await resource.CopyToAsync(file, ct);
                if (new FileInfo(path).Length != resource.Length) throw new ValidationException("Incomplete resource upload.");
                Validate(path, ext);
            }
            foreach (var item in staged) await storage.UploadFileAsync(Container, item.Blob, item.Path, "application/octet-stream", ct);
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await Check(courseId, lessonId, true, ct);
            if (await db.LessonResources.CountAsync(x => x.LessonId == lessonId, ct) + staged.Count > 20) throw new ValidationException("Maximum 20 resources per lesson.");
            foreach (var item in staged) db.LessonResources.Add(new LessonResource { LessonId = lessonId, FileName = item.Name, BlobName = item.Blob, SizeBytes = item.Size, CreatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            TempData["Success"] = $"{staged.Count} resource(s) attached.";
        }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
        catch (ValidationException ex) { TempData["Error"] = ex.Message; }
        catch (Exception ex) when (!ct.IsCancellationRequested) { logger.LogError(ex, "Resource upload failed."); TempData["Error"] = "Resource upload failed. Check the application log."; }
        finally { foreach (var item in staged) if (System.IO.File.Exists(item.Path)) System.IO.File.Delete(item.Path); }
        return Back(courseId, lessonId);
    }
    private static void Validate(string path, string ext)
    {
        using var file = System.IO.File.OpenRead(path);
        Span<byte> head = stackalloc byte[5]; file.ReadExactly(head); file.Position = 0;
        if (ext == ".pdf") { if (!head.SequenceEqual("%PDF-"u8)) throw new ValidationException("Invalid PDF signature."); return; }
        if (head[0] != 0x50 || head[1] != 0x4b) throw new ValidationException("Invalid archive signature.");
        try
        {
            using var zip = new ZipArchive(file, ZipArchiveMode.Read);
            if (zip.Entries.Count > 10000) throw new ValidationException("Archive contains too many entries.");
            if (ext != ".zip" && (zip.GetEntry("[Content_Types].xml") is null || zip.GetEntry(ext == ".docx" ? "word/document.xml" : "ppt/presentation.xml") is null)) throw new ValidationException("Invalid Office document structure.");
        }
        catch (InvalidDataException) { throw new ValidationException("Invalid archive."); }
    }
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Download(int courseId, int lessonId, int id, CancellationToken ct)
    {
        if (!environment.IsDevelopment()) return NotFound();
        try { await Check(courseId, lessonId, false, ct); }
        catch (NotFoundException) { return NotFound(); } catch (ForbiddenException) { return Forbid(); }
        var item = await db.LessonResources.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.LessonId == lessonId, ct);
        if (item is null) return NotFound();
        var path = Path.Combine(Path.GetTempPath(), "eduhub-resource-" + Guid.NewGuid().ToString("N"));
        try
        {
            await storage.DownloadToFileAsync(Container, item.BlobName, path, ct);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.DeleteOnClose | FileOptions.Asynchronous), "application/octet-stream", item.FileName);
        }
        catch { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); throw; }
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int courseId, int lessonId, int id, CancellationToken ct)
    {
        if (!environment.IsDevelopment()) return NotFound();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await Check(courseId, lessonId, true, ct);
            var item = await db.LessonResources.SingleOrDefaultAsync(x => x.Id == id && x.LessonId == lessonId, ct);
            if (item is null) return NotFound();
            db.LessonResources.Remove(item); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            TempData["Success"] = "Resource removed.";
        }
        catch (NotFoundException) { return NotFound(); } catch (ForbiddenException) { return Forbid(); }
        return Back(courseId, lessonId);
    }
}
