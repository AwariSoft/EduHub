using System.ComponentModel.DataAnnotations;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Data.Storage;
using EduHub.Services.Courses;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduHub.Services.Curriculum;

public sealed record LessonDto(int LessonId, string Title, string? Description, int DurationSeconds, bool IsFreePreview, string? VideoUrl);

public sealed record SectionDto(int SectionId, string Title, IReadOnlyList<LessonDto> Lessons);

public sealed record CurriculumDto(int CourseId, string CourseTitle, CourseStatus Status, IReadOnlyList<SectionDto> Sections, bool HasLearnerHistory = false)
{
    public bool CanEditContent => CourseEditingPolicy.CanEditContent(Status, HasLearnerHistory);
}

public sealed record LessonRequest(string Title, string? Description, int DurationSeconds, bool IsFreePreview, string? VideoUrl);

/// <summary>Target top-to-bottom order of one section and the lesson ids it contains.</summary>
public sealed record SectionLayout(int SectionId, IReadOnlyList<int> LessonIds);

public interface ICurriculumService
{
    Task<CurriculumDto> GetAsync(int instructorId, int courseId, CancellationToken ct = default);
    Task<int> AddSectionAsync(int instructorId, int courseId, string title, CancellationToken ct = default);
    Task RenameSectionAsync(int instructorId, int courseId, int sectionId, string title, CancellationToken ct = default);
    Task DeleteSectionAsync(int instructorId, int courseId, int sectionId, CancellationToken ct = default);
    Task<int> AddLessonAsync(int instructorId, int courseId, int sectionId, LessonRequest request, CancellationToken ct = default);
    Task UpdateLessonAsync(int instructorId, int courseId, int lessonId, LessonRequest request, CancellationToken ct = default);
    Task DeleteLessonAsync(int instructorId, int courseId, int lessonId, CancellationToken ct = default);

    /// <summary>Replaces the whole order. The layout must list every current section and lesson exactly once.</summary>
    Task SaveLayoutAsync(int instructorId, int courseId, IReadOnlyList<SectionLayout> layout, CancellationToken ct = default);

    /// <summary>Moves a section by <paramref name="delta"/> positions. Out-of-range moves are a no-op.</summary>
    Task MoveSectionAsync(int instructorId, int courseId, int sectionId, int delta, CancellationToken ct = default);

    /// <summary>Moves a lesson within its own section. Out-of-range moves are a no-op.</summary>
    Task MoveLessonAsync(int instructorId, int courseId, int lessonId, int delta, CancellationToken ct = default);
}

public class CurriculumService : ICurriculumService
{
    public const int MaxDurationSeconds = 43200; // 12 hours

    private const int MaxTitle = 256;
    private const int MaxDescription = 5000;
    private const int MaxVideoUrl = 2048;

    private readonly ApplicationDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly ICourseService _courses;
    private readonly IMediaStorage _media;
    private readonly MediaOptions _mediaOptions;
    private readonly ILogger<CurriculumService> _logger;

    public CurriculumService(ApplicationDbContext db, IUnitOfWork uow, ICourseService courses,
        IMediaStorage media, IOptions<MediaOptions> mediaOptions, ILogger<CurriculumService> logger)
    {
        _db = db;
        _uow = uow;
        _courses = courses;
        _media = media;
        _mediaOptions = mediaOptions.Value;
        _logger = logger;
    }

    public async Task<CurriculumDto> GetAsync(int instructorId, int courseId, CancellationToken ct = default)
    {
        var course = await _courses.GetOwnedAsync(instructorId, courseId, ct);

        var sections = await _db.Sections.AsNoTracking()
            .Where(s => s.CourseId == courseId)
            .OrderBy(s => s.OrderIndex)
            .Select(s => new { s.SectionId, s.Title })
            .ToListAsync(ct);

        var lessons = await _db.Lessons.AsNoTracking()
            .Where(l => l.Section.CourseId == courseId)
            .OrderBy(l => l.OrderIndex)
            .Select(l => new { l.SectionId, l.LessonId, l.Title, l.Description, l.DurationSeconds, l.IsFreePreview, l.VideoUrl })
            .ToListAsync(ct);

        var lessonsBySection = lessons
            .GroupBy(l => l.SectionId)
            .ToDictionary(g => g.Key, g => g.Select(l => new LessonDto(l.LessonId, l.Title, l.Description,
                l.DurationSeconds, l.IsFreePreview, l.VideoUrl)).ToList() as IReadOnlyList<LessonDto>);

        var sectionDtos = sections
            .Select(s => new SectionDto(s.SectionId, s.Title,
                lessonsBySection.TryGetValue(s.SectionId, out var list) ? list : Array.Empty<LessonDto>()))
            .ToList();

        return new CurriculumDto(course.CourseId, course.Title, course.Status, sectionDtos, course.HasLearnerHistory);
    }

    public async Task<int> AddSectionAsync(int instructorId, int courseId, string title, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await RequireContentEditAsync(instructorId, courseId, ct);
        var name = RequireText(title, MaxTitle, "Section title");

        var section = new Section
        {
            CourseId = courseId,
            Title = name,
            OrderIndex = await _db.Sections.CountAsync(s => s.CourseId == courseId, ct),
        };
        _db.Sections.Add(section);
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return section.SectionId;
    }

    public async Task RenameSectionAsync(int instructorId, int courseId, int sectionId, string title, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await RequireContentEditAsync(instructorId, courseId, ct);
        var section = await LoadSectionAsync(courseId, sectionId, withLessons: false, ct);
        section.Title = RequireText(title, MaxTitle, "Section title");
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task DeleteSectionAsync(int instructorId, int courseId, int sectionId, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await RequireContentEditAsync(instructorId, courseId, ct);
        var sections = await LoadSectionsAsync(courseId, ct);
        var section = sections.FirstOrDefault(s => s.SectionId == sectionId) ?? throw new NotFoundException();

        var lessonIds = section.Lessons.Select(l => l.LessonId).ToList();
        var orphanedBlobs = await DetachVideosAsync(lessonIds, ct);
        await RemoveProgressAsync(lessonIds, ct);
        _db.Lessons.RemoveRange(section.Lessons.ToList());
        _db.Sections.Remove(section);
        sections.Remove(section);
        Compact(sections, (s, i) => s.OrderIndex = i);
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await DeleteBlobsAsync(orphanedBlobs, ct);
    }

    public async Task<int> AddLessonAsync(int instructorId, int courseId, int sectionId, LessonRequest request, CancellationToken ct = default)
    {
        await using var tx = _db.Database.CurrentTransaction is null ? await _db.Database.BeginTransactionAsync(ct) : null;
        await RequireContentEditAsync(instructorId, courseId, ct);
        await LoadSectionAsync(courseId, sectionId, withLessons: false, ct);
        var v = NormalizeLesson(request);

        var lesson = new Lesson
        {
            SectionId = sectionId,
            Title = v.Title,
            Description = v.Description,
            DurationSeconds = v.DurationSeconds,
            IsFreePreview = v.IsFreePreview,
            VideoUrl = v.VideoUrl,
            OrderIndex = await _db.Lessons.CountAsync(l => l.SectionId == sectionId, ct),
        };
        _db.Lessons.Add(lesson);
        await _uow.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return lesson.LessonId;
    }

    public async Task UpdateLessonAsync(int instructorId, int courseId, int lessonId, LessonRequest request, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await RequireContentEditAsync(instructorId, courseId, ct);
        var lesson = await LoadLessonAsync(courseId, lessonId, ct);
        var v = NormalizeLesson(request);

        lesson.Title = v.Title;
        lesson.Description = v.Description;
        lesson.DurationSeconds = v.DurationSeconds;
        lesson.IsFreePreview = v.IsFreePreview;
        lesson.VideoUrl = v.VideoUrl;
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task DeleteLessonAsync(int instructorId, int courseId, int lessonId, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await RequireContentEditAsync(instructorId, courseId, ct);
        var lesson = await LoadLessonAsync(courseId, lessonId, ct);

        var siblings = await _db.Lessons
            .Where(l => l.SectionId == lesson.SectionId)
            .OrderBy(l => l.OrderIndex)
            .ToListAsync(ct);
        siblings.Remove(lesson);
        var orphanedBlobs = await DetachVideosAsync([lesson.LessonId], ct);
        await RemoveProgressAsync([lesson.LessonId], ct);
        _db.Lessons.Remove(lesson);
        Compact(siblings, (l, i) => l.OrderIndex = i);
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await DeleteBlobsAsync(orphanedBlobs, ct);
    }

    // LessonProgress→Lesson is NoAction, so progress rows must go in the same unit of work, before the lessons.
    private async Task RemoveProgressAsync(IReadOnlyCollection<int> lessonIds, CancellationToken ct)
    {
        if (lessonIds.Count == 0) return;
        var progress = await _db.LessonProgresses
            .Where(p => lessonIds.Contains(p.LessonId))
            .ToListAsync(ct);
        _db.LessonProgresses.RemoveRange(progress);
    }

    public async Task SaveLayoutAsync(int instructorId, int courseId, IReadOnlyList<SectionLayout> layout, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(layout);
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await RequireContentEditAsync(instructorId, courseId, ct);
        var sections = await LoadSectionsAsync(courseId, ct);
        ApplyLayout(sections, layout);
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task MoveSectionAsync(int instructorId, int courseId, int sectionId, int delta, CancellationToken ct = default)
    {
        var current = await GetAsync(instructorId, courseId, ct);
        RequireContentEdit(current.CanEditContent);

        var ordered = current.Sections.ToList();
        var from = ordered.FindIndex(s => s.SectionId == sectionId);
        if (from < 0) throw new NotFoundException();
        var to = from + delta;
        if (to < 0 || to >= ordered.Count) return;

        var moved = ordered[from];
        ordered.RemoveAt(from);
        ordered.Insert(to, moved);

        await SaveLayoutAsync(instructorId, courseId,
            ordered.Select(s => new SectionLayout(s.SectionId, s.Lessons.Select(l => l.LessonId).ToList())).ToList(), ct);
    }

    public async Task MoveLessonAsync(int instructorId, int courseId, int lessonId, int delta, CancellationToken ct = default)
    {
        var current = await GetAsync(instructorId, courseId, ct);
        RequireContentEdit(current.CanEditContent);

        var section = current.Sections.FirstOrDefault(s => s.Lessons.Any(l => l.LessonId == lessonId))
            ?? throw new NotFoundException();
        var ids = section.Lessons.Select(l => l.LessonId).ToList();
        var from = ids.IndexOf(lessonId);
        var to = from + delta;
        if (to < 0 || to >= ids.Count) return;

        ids.RemoveAt(from);
        ids.Insert(to, lessonId);

        await SaveLayoutAsync(instructorId, courseId,
            current.Sections.Select(s => new SectionLayout(s.SectionId,
                s.SectionId == section.SectionId ? ids : s.Lessons.Select(l => l.LessonId).ToList())).ToList(), ct);
    }

    private static void ApplyLayout(List<Section> sections, IReadOnlyList<SectionLayout> layout)
    {
        var sectionIds = layout.Select(s => s.SectionId).ToList();
        var lessonIds = layout.SelectMany(s => s.LessonIds).ToList();
        if (sectionIds.Distinct().Count() != sectionIds.Count || lessonIds.Distinct().Count() != lessonIds.Count)
            throw new ValidationException("Each section and lesson may appear only once in the layout.");

        var sectionById = sections.ToDictionary(s => s.SectionId);
        var lessonById = sections.SelectMany(s => s.Lessons).ToDictionary(l => l.LessonId);

        // Identifiers outside this course are treated as not found, never as a partial match.
        if (sectionIds.Any(id => !sectionById.ContainsKey(id)) || lessonIds.Any(id => !lessonById.ContainsKey(id)))
            throw new NotFoundException();

        // A layout that omits current items was built from an older view (for example, another tab added a section).
        if (sectionIds.Count != sectionById.Count || lessonIds.Count != lessonById.Count)
            throw new ConflictException("The curriculum changed in another window. Reload and try again.");

        for (var i = 0; i < layout.Count; i++)
        {
            var section = sectionById[layout[i].SectionId];
            section.OrderIndex = i;
            for (var j = 0; j < layout[i].LessonIds.Count; j++)
            {
                var lesson = lessonById[layout[i].LessonIds[j]];
                lesson.SectionId = section.SectionId;
                lesson.Section = section;
                lesson.OrderIndex = j;
            }
        }
    }

    private async Task<List<Section>> LoadSectionsAsync(int courseId, CancellationToken ct) =>
        await _db.Sections.Include(s => s.Lessons)
            .Where(s => s.CourseId == courseId)
            .OrderBy(s => s.OrderIndex)
            .ToListAsync(ct);

    private async Task<Section> LoadSectionAsync(int courseId, int sectionId, bool withLessons, CancellationToken ct)
    {
        var query = _db.Sections.Where(s => s.SectionId == sectionId && s.CourseId == courseId);
        if (withLessons) query = query.Include(s => s.Lessons);
        return await query.FirstOrDefaultAsync(ct) ?? throw new NotFoundException();
    }

    private async Task<Lesson> LoadLessonAsync(int courseId, int lessonId, CancellationToken ct) =>
        await _db.Lessons.FirstOrDefaultAsync(l => l.LessonId == lessonId && l.Section.CourseId == courseId, ct)
        ?? throw new NotFoundException();

    /// <summary>
    /// The VideoAsset foreign key does not cascade, so video rows must be removed explicitly before their lessons.
    /// Returns the blobs to delete once the transaction has committed. A video still being transcoded blocks the delete,
    /// because the worker would otherwise write output for a lesson that no longer exists.
    /// </summary>
    private async Task<List<(string Container, string Blob)>> DetachVideosAsync(IReadOnlyCollection<int> lessonIds, CancellationToken ct)
    {
        var videos = await _db.VideoAssets.Where(v => lessonIds.Contains(v.LessonId)).ToListAsync(ct);
        if (videos.Any(v => v.Status == VideoStatus.Processing))
            throw new ConflictException("A video is being processed. Try again when processing finishes.");

        var blobs = new List<(string Container, string Blob)>();
        foreach (var video in videos)
        {
            blobs.Add((_mediaOptions.UploadsContainer, video.UploadBlobName));
            if (video.VideoBlobName is not null) blobs.Add((_mediaOptions.VideosContainer, video.VideoBlobName));
            if (video.PosterBlobName is not null) blobs.Add((_mediaOptions.VideosContainer, video.PosterBlobName));
        }

        _db.VideoAssets.RemoveRange(videos);
        return blobs;
    }

    /// <summary>
    /// Best effort after commit. A failed delete leaves an orphan blob (logged) but never a dangling database row.
    /// </summary>
    private async Task DeleteBlobsAsync(List<(string Container, string Blob)> blobs, CancellationToken ct)
    {
        foreach (var (container, blob) in blobs)
        {
            try
            {
                await _media.DeleteAsync(container, blob, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not delete orphaned media blob {Container}/{Blob}.", container, blob);
            }
        }
    }

    private async Task RequireContentEditAsync(int instructorId, int courseId, CancellationToken ct)
    {
        // Same course-row lock as submission/approval and media import. Hold it through the mutation.
        if (!await _db.Courses.FromSqlInterpolated($"SELECT * FROM dbo.Course WITH (UPDLOCK,HOLDLOCK) WHERE CourseId={courseId} AND InstructorProfileId={instructorId}").AnyAsync(ct))
            throw new NotFoundException();
        var course = await _courses.GetOwnedAsync(instructorId, courseId, ct);
        RequireContentEdit(course.CanEditContent);
    }

    private static void RequireContentEdit(bool editable)
    {
        if (!editable)
            throw new ForbiddenException("Learning content can only change in a non-public course without enrollment or order history.");
    }

    // Keeps OrderIndex contiguous (0..n-1) after a removal so inserts can use Count as the next index.
    private static void Compact<T>(IList<T> items, Action<T, int> setIndex)
    {
        for (var i = 0; i < items.Count; i++) setIndex(items[i], i);
    }

    private static string RequireText(string? value, int max, string label)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > max)
            throw new ValidationException($"{label} is required and must be at most {max} characters.");
        return text;
    }

    private static LessonRequest NormalizeLesson(LessonRequest r)
    {
        var title = RequireText(r.Title, MaxTitle, "Lesson title");
        var description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        if (description is not null && description.Length > MaxDescription)
            throw new ValidationException($"Lesson description must be at most {MaxDescription} characters.");
        if (r.DurationSeconds is < 1 or > MaxDurationSeconds)
            throw new ValidationException("Duration must be between 1 second and 12 hours.");
        var videoUrl = string.IsNullOrWhiteSpace(r.VideoUrl) ? null : r.VideoUrl.Trim();
        if (videoUrl is not null &&
            (videoUrl.Length > MaxVideoUrl || !Uri.TryCreate(videoUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
            throw new ValidationException($"Video URL must be an https link of at most {MaxVideoUrl} characters.");
        return new LessonRequest(title, description, r.DurationSeconds, r.IsFreePreview, videoUrl);
    }
}
