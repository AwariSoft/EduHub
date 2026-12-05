using System.ComponentModel.DataAnnotations;
using EduHub.Services.Abstractions;
using EduHub.Services.Exceptions;
using EduHub.Services.Media;
using EduHub.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Instructor.Controllers;

public sealed class LessonMediaController(LocalLessonMedia media, ICurrentUser me, MediaAuthoring authoring,
    ILogger<LessonMediaController> logger) : InstructorAreaController
{
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(110L * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 110L * 1024 * 1024)]
    public async Task<IActionResult> Upload(int courseId, int lessonId, IFormFile? video, CancellationToken ct)
    {
        if (!authoring.Enabled) return NotFound();
        try
        {
            if (video is null) throw new ValidationException("Select a video first.");
            await using var input = video.OpenReadStream();
            await media.UploadAsync(me.UserId!.Value, courseId, lessonId, input, video.Length, Path.GetExtension(video.FileName), ct);
            return Ok(new { message = "Video uploaded and processed." });
        }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
        catch (ValidationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (Exception ex) when (!ct.IsCancellationRequested) { logger.LogError(ex, "Lesson media upload failed."); return StatusCode(500, new { message = "Video could not be saved. Check the application log." }); }
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(110L * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 110L * 1024 * 1024)]
    public async Task<IActionResult> Import(int courseId, int sectionId, IFormFile? video, CancellationToken ct)
    {
        if (!authoring.Enabled) return NotFound();
        if (!ModelState.IsValid || video is null) return BadRequest(new { message = "Select a video first." });
        try
        {
            var title = Path.GetFileNameWithoutExtension(video.FileName.Replace('\\', '/')).Trim();
            if (title.Length is < 1 or > 256) throw new ValidationException("Use a file name between 1 and 256 characters.");
            await using var input = video.OpenReadStream();
            var id = await media.ImportAsync(me.UserId!.Value, courseId, sectionId, title, input, video.Length,
                Path.GetExtension(video.FileName), ct);
            return Ok(new { message = "Video ready. Lesson added.", editUrl = Url.Action("EditLesson", "Curriculum", new { courseId, lessonId = id }) });
        }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
        catch (ValidationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Lesson video import failed.");
            return StatusCode(500, new { message = "Video could not be imported. Check the curriculum before retrying." });
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int courseId, int lessonId, CancellationToken ct)
    {
        if (!authoring.Enabled) return NotFound();
        try { await media.RemoveAsync(me.UserId!.Value, courseId, lessonId, ct); TempData["Success"] = "Video removed."; }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
        return RedirectToAction("EditLesson", "Curriculum", new { courseId, lessonId });
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Play(int courseId, int lessonId, CancellationToken ct)
    {
        if (!authoring.Enabled) return NotFound();
        try { return File(await media.OpenAsync(me.UserId!.Value, courseId, lessonId, ct), "video/mp4", enableRangeProcessing: true); }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Poster(int courseId, int lessonId, CancellationToken ct)
    {
        if (!authoring.Enabled) return NotFound();
        try { return File(await media.OpenAsync(me.UserId!.Value, courseId, lessonId, ct, poster: true), "image/jpeg"); }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
    }
}
