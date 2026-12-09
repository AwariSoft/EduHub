using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Commerce;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduHub.Services.Catalog;

// R03: public landing-page discovery. Full catalog/course detail is a separate recovery task (R05).
public sealed record LandingCategoryDto(int Id, string Name);
public sealed record LandingCourseDto(int Id, string Title, string Category, string Instructor, CourseLevel Level,
    decimal Price, decimal Rating, int ReviewCount, int Lessons, int DurationSeconds, bool HasThumbnail = false);
public sealed record LandingCatalogDto(IReadOnlyList<LandingCategoryDto> Categories,
    IReadOnlyList<LandingCourseDto> Courses, string Search, int? CategoryId, bool FreeOnly,
    int Page, int TotalPages, int Matches, int PublishedCourses, int ActiveStudents, string Currency)
{
    public static LandingCatalogDto Empty { get; } = new([], [], "", null, false, 1, 1, 0, 0, 0, CurrencyRules.DefaultCurrency);
}

public interface ILandingCatalogService
{
    Task<LandingCatalogDto> GetAsync(string? search, int? categoryId, bool freeOnly, int page,
        CancellationToken ct = default);
}

public sealed class LandingCatalogService(ApplicationDbContext db, IOptions<CommerceOptions> commerce)
    : ILandingCatalogService
{
    private const int PageSize = 3;

    public async Task<LandingCatalogDto> GetAsync(string? search, int? categoryId, bool freeOnly, int page,
        CancellationToken ct = default)
    {
        var term = (search ?? string.Empty).Trim();
        if (term.Length > 100) term = term[..100];

        // BR-02, BR-22 and BR-26: never expose unpublished, soft-deleted, or deactivated instructor courses.
        // Use the existing named Course soft-delete filter; do not bypass it.
        var visible = db.Courses.AsNoTracking().Where(c => c.Status == CourseStatus.Published &&
            !c.IsDeleted && c.InstructorProfile.User.IsActive &&
            c.InstructorProfile.ApprovalStatus == InstructorApprovalStatus.Approved);
        var published = await visible.CountAsync(ct);
        var categories = await visible.Select(c => new { c.CategoryId, c.Category.Name }).Distinct()
            .OrderBy(c => c.Name).Select(c => new LandingCategoryDto(c.CategoryId, c.Name)).ToListAsync(ct);
        var query = visible;
        if (categoryId is int id) query = query.Where(c => c.CategoryId == id);
        if (freeOnly) query = query.Where(c => c.Price == 0m);
        if (term.Length != 0)
            query = query.Where(c => c.Title.Contains(term) || c.Description.Contains(term) ||
                c.Category.Name.Contains(term));

        var matches = await query.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(matches / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);
        // Deterministic ordering, bounded query, real data only. Prices are list prices; checkout remains authoritative.
        var courses = await query.OrderByDescending(c => c.ReviewCount).ThenByDescending(c => c.PublishedAtUtc)
            .ThenBy(c => c.CourseId).Skip((page - 1) * PageSize).Take(PageSize)
            .Select(c => new LandingCourseDto(c.CourseId, c.Title, c.Category.Name,
                c.InstructorProfile.User.DisplayName, c.Level, c.Price, c.AverageRating, c.ReviewCount,
                c.Sections.SelectMany(s => s.Lessons).Count(),
                c.Sections.SelectMany(s => s.Lessons).Sum(l => (int?)l.DurationSeconds) ?? 0,
                c.ThumbnailPath != null && c.ThumbnailPath.StartsWith("thumb-")))
            .ToListAsync(ct);
        var activeStudents = await db.StudentProfiles.AsNoTracking().CountAsync(s => s.User.IsActive, ct);
        return new(categories, courses, term, categoryId, freeOnly, page, totalPages, matches,
            published, activeStudents, commerce.Value.Currency);
    }
}
