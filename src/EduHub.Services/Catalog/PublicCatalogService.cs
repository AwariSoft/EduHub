using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Commerce;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduHub.Services.Catalog;

public sealed record CatalogFilter(string? Q = null, int? CategoryId = null, int? InstructorId = null,
    CourseLevel? Level = null, string? Price = null, string? Sort = null, int Page = 1);
public sealed record CatalogChoice(int Id, string Name);
public sealed record PublicCourseCard(int Id, string Title, string Category, string Instructor, CourseLevel Level,
    decimal Price, decimal Rating, int ReviewCount, int Lessons, int DurationSeconds, bool HasThumbnail = false);
public sealed record PublicCatalogPage(CatalogFilter Filter, IReadOnlyList<CatalogChoice> Categories,
    IReadOnlyList<CatalogChoice> Instructors, IReadOnlyList<PublicCourseCard> Courses, int Matches, int TotalPages, string Currency);
public sealed record PublicLesson(string Title, int DurationSeconds, bool IsFreePreview);
public sealed record PublicSection(string Title, IReadOnlyList<PublicLesson> Lessons);
public sealed record PublicCourseDetail(PublicCourseCard Course, string Description, string? InstructorBio,
    IReadOnlyList<string> Tags, IReadOnlyList<PublicSection> Sections, bool HasAccess, string Currency, string? ShortDescription = null, string? Language = null, bool DescriptionIsFormatted = false);

public interface IPublicCatalogService
{
    Task<PublicCatalogPage> BrowseAsync(CatalogFilter filter, CancellationToken ct = default);
    Task<PublicCourseDetail?> GetAsync(int id, int? studentId, CancellationToken ct = default);
}

public sealed class PublicCatalogService(ApplicationDbContext db, IOptions<CommerceOptions> commerce) : IPublicCatalogService
{
    private const int PageSize = 9;
    private IQueryable<Course> Visible() => db.Courses.AsNoTracking().Where(c =>
        c.Status == CourseStatus.Published && !c.IsDeleted && c.InstructorProfile.User.IsActive &&
        c.InstructorProfile.ApprovalStatus == InstructorApprovalStatus.Approved);

    private static IQueryable<PublicCourseCard> Cards(IQueryable<Course> courses) => courses.Select(c =>
        new PublicCourseCard(c.CourseId, c.Title, c.Category.Name, c.InstructorProfile.User.DisplayName,
            c.Level, c.Price, c.AverageRating, c.ReviewCount, c.Sections.SelectMany(s => s.Lessons).Count(),
            c.Sections.SelectMany(s => s.Lessons).Sum(l => (int?)l.DurationSeconds) ?? 0, c.ThumbnailPath != null && c.ThumbnailPath.StartsWith("thumb-")));

    public async Task<PublicCatalogPage> BrowseAsync(CatalogFilter filter, CancellationToken ct = default)
    {
        var term = (filter.Q ?? "").Trim();
        if (term.Length > 100) term = term[..100];
        var sort = filter.Sort is "newest" or "price-asc" or "price-desc" or "rating" ? filter.Sort : "popular";
        var price = filter.Price is "free" or "paid" ? filter.Price : "all";
        var level = filter.Level is CourseLevel value && Enum.IsDefined(value) ? filter.Level : null;
        var visible = Visible();
        var categories = await visible.Select(c => new { c.CategoryId, c.Category.Name }).Distinct()
            .OrderBy(c => c.Name).ThenBy(c => c.CategoryId).Select(c => new CatalogChoice(c.CategoryId, c.Name)).ToListAsync(ct);
        var instructors = await visible.Select(c => new { c.InstructorProfileId, c.InstructorProfile.User.DisplayName }).Distinct()
            .OrderBy(c => c.DisplayName).ThenBy(c => c.InstructorProfileId)
            .Select(c => new CatalogChoice(c.InstructorProfileId, c.DisplayName)).ToListAsync(ct);
        var query = visible;
        if (filter.CategoryId is int category) query = query.Where(c => c.CategoryId == category);
        if (filter.InstructorId is int instructor) query = query.Where(c => c.InstructorProfileId == instructor);
        if (level.HasValue) query = query.Where(c => c.Level == level.Value);
        if (price == "free") query = query.Where(c => c.Price == 0m);
        if (price == "paid") query = query.Where(c => c.Price > 0m);
        if (term.Length != 0) query = query.Where(c => c.Title.Contains(term) || c.Description.Contains(term) || (c.ShortDescription != null && c.ShortDescription.Contains(term)) ||
            c.Category.Name.Contains(term) || c.InstructorProfile.User.DisplayName.Contains(term) ||
            c.CourseTags.Any(t => t.Tag.Name.Contains(term)));
        var matches = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(matches / (double)PageSize));
        var page = Math.Clamp(filter.Page, 1, pages);
        var ordered = sort switch
        {
            "newest" => query.OrderByDescending(c => c.PublishedAtUtc),
            "price-asc" => query.OrderBy(c => c.Price),
            "price-desc" => query.OrderByDescending(c => c.Price),
            "rating" => query.OrderByDescending(c => c.AverageRating).ThenByDescending(c => c.ReviewCount),
            _ => query.OrderByDescending(c => c.ReviewCount).ThenByDescending(c => c.PublishedAtUtc)
        };
        var cards = await Cards(ordered.ThenBy(c => c.CourseId).Skip((page - 1) * PageSize).Take(PageSize)).ToListAsync(ct);
        return new(filter with { Q = term, Price = price, Sort = sort, Level = level, Page = page },
            categories, instructors, cards, matches, pages, commerce.Value.Currency);
    }

    public async Task<PublicCourseDetail?> GetAsync(int id, int? studentId, CancellationToken ct = default)
    {
        var visible = Visible().Where(c => c.CourseId == id);
        var card = await Cards(visible).SingleOrDefaultAsync(ct);
        if (card is null) return null;
        var detail = await visible.Select(c => new { c.Description, c.InstructorProfile.Bio, c.ShortDescription, c.Language, c.DescriptionIsFormatted }).SingleOrDefaultAsync(ct);
        if (detail is null) return null;
        var tags = await visible.SelectMany(c => c.CourseTags).OrderBy(t => t.Tag.Name)
            .Select(t => t.Tag.Name).ToListAsync(ct);
        // Public metadata only: never select video URLs, storage keys, resources or protected lesson descriptions.
        var sections = await visible.SelectMany(c => c.Sections).OrderBy(s => s.OrderIndex).ThenBy(s => s.SectionId)
            .Select(s => new { s.Title, Lessons = s.Lessons.OrderBy(l => l.OrderIndex).ThenBy(l => l.LessonId)
                .Select(l => new PublicLesson(l.Title, l.DurationSeconds, l.IsFreePreview)).ToList() }).ToListAsync(ct);
        var access = studentId.HasValue && await db.Enrollments.AsNoTracking().AnyAsync(e =>
            e.StudentId == studentId.Value && e.CourseId == id &&
            (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed), ct);
        return new(card, detail.Description, detail.Bio, tags,
            sections.Select(s => new PublicSection(s.Title, s.Lessons)).ToList(), access, commerce.Value.Currency, detail.ShortDescription, detail.Language, detail.DescriptionIsFormatted);
    }
}
