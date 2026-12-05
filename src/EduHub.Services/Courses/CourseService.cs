using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Courses;

public sealed record CourseListItemDto(int CourseId, string Title, CourseStatus Status, CourseLevel Level,
    decimal Price, string CategoryName, DateTime UpdatedAtUtc, int EnrollmentCount = 0, bool HasThumbnail = false);

public sealed record CourseDetailDto(int CourseId, string Title, string Description, int CategoryId,
    CourseLevel Level, decimal Price, CourseStatus Status, byte[] RowVersion, string? ShortDescription = null, string? Language = null,
    bool DescriptionIsFormatted = false, bool HasThumbnail = false, bool HasLearnerHistory = false)
{
    public bool CanEditContent => CourseEditingPolicy.CanEditContent(Status, HasLearnerHistory);
}

public sealed record CourseEditRequest(string Title, string Description, int CategoryId, CourseLevel Level, decimal Price,
    string? ShortDescription = null, string? Language = null, bool DescriptionIsFormatted = false,
    string? NewThumbnailKey = null, bool RemoveThumbnail = false);

public sealed record CategoryOptionDto(int CategoryId, string Name);

/// <summary>Counts of the instructor's own courses by status. Enrollment and revenue arrive with W2-14 and W3.</summary>
public sealed record InstructorCourseSummaryDto(int Total, int Draft, int PendingApproval, int Published, int Rejected, int Unpublished);

public sealed record InstructorEnrollmentSummaryDto(int Learners, int Active, int Completed);
public sealed record InstructorStudentRowDto(string DisplayName, EnrollmentStatus Status, DateTime EnrolledAtUtc);
public sealed record InstructorRosterDto(int CourseId, string CourseTitle, int Page, int Total, IReadOnlyList<InstructorStudentRowDto> Students);
public sealed record InstructorEarningsDto(string Currency, decimal NetRecordedEarnings);

public interface ICourseService
{
    Task<IReadOnlyList<CourseListItemDto>> ListOwnedAsync(int instructorId, CancellationToken ct = default);
    Task<InstructorCourseSummaryDto> GetSummaryAsync(int instructorId, CancellationToken ct = default);

    Task<InstructorEnrollmentSummaryDto> GetEnrollmentSummaryAsync(int instructorId, CancellationToken ct = default);
    Task<InstructorRosterDto> GetRosterAsync(int instructorId, int courseId, int page, CancellationToken ct = default);
    Task<IReadOnlyList<InstructorEarningsDto>> GetRecordedEarningsAsync(int instructorId, CancellationToken ct = default);

    /// <summary>Reference data shared by all instructors; not owner-scoped.</summary>
    Task<IReadOnlyList<CategoryOptionDto>> GetCategoriesAsync(CancellationToken ct = default);

    /// <summary>NotFound unless the course belongs to <paramref name="instructorId"/>.</summary>
    Task<CourseDetailDto> GetOwnedAsync(int instructorId, int courseId, CancellationToken ct = default);

    Task<int> CreateAsync(int instructorId, CourseEditRequest request, CancellationToken ct = default);

    /// <summary>Only non-public editable statuses may change course information; <paramref name="rowVersion"/> is the value the caller loaded.</summary>
    Task UpdateDraftAsync(int instructorId, int courseId, CourseEditRequest request, byte[] rowVersion, CancellationToken ct = default);
}

public class CourseService : ICourseService
{
    private const decimal MaxPrice = 10000m;

    private readonly ApplicationDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public CourseService(ApplicationDbContext db, IUnitOfWork uow, ICurrentUser currentUser, IClock clock)
    {
        _db = db;
        _uow = uow;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<IReadOnlyList<CourseListItemDto>> ListOwnedAsync(int instructorId, CancellationToken ct = default)
    {
        await EnsureApprovedInstructorAsync(instructorId, ct);
        return await _db.Courses.AsNoTracking()
            .Where(c => c.InstructorProfileId == instructorId)
            .OrderByDescending(c => c.UpdatedAtUtc).ThenBy(c => c.CourseId)
            .Select(c => new CourseListItemDto(c.CourseId, c.Title, c.Status, c.Level, c.Price, c.Category.Name, c.UpdatedAtUtc,
                _db.Enrollments.Count(e => e.CourseId == c.CourseId), c.ThumbnailPath != null && c.ThumbnailPath.StartsWith("thumb-")))
            .ToListAsync(ct);
    }

    public async Task<InstructorCourseSummaryDto> GetSummaryAsync(int instructorId, CancellationToken ct = default)
    {
        await EnsureApprovedInstructorAsync(instructorId, ct);
        var counts = await _db.Courses.AsNoTracking()
            .Where(c => c.InstructorProfileId == instructorId)
            .GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        int For(CourseStatus s) => counts.FirstOrDefault(x => x.Status == s)?.Count ?? 0;
        return new InstructorCourseSummaryDto(
            Total: counts.Sum(x => x.Count),
            Draft: For(CourseStatus.Draft),
            PendingApproval: For(CourseStatus.PendingApproval),
            Published: For(CourseStatus.Published),
            Rejected: For(CourseStatus.Rejected),
            Unpublished: For(CourseStatus.Unpublished));
    }

    public async Task<InstructorEnrollmentSummaryDto> GetEnrollmentSummaryAsync(int instructorId, CancellationToken ct = default)
    {
        await EnsureApprovedInstructorAsync(instructorId, ct);
        var access = _db.Enrollments.AsNoTracking().Where(e => e.Course.InstructorProfileId == instructorId &&
            (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed));
        var learners = await access.Select(e => e.StudentId).Distinct().CountAsync(ct);
        var active = await access.CountAsync(e => e.Status == EnrollmentStatus.Active, ct);
        var completed = await access.CountAsync(e => e.Status == EnrollmentStatus.Completed, ct);
        return new InstructorEnrollmentSummaryDto(learners, active, completed);
    }

    public async Task<InstructorRosterDto> GetRosterAsync(int instructorId, int courseId, int page, CancellationToken ct = default)
    {
        var course = await LoadOwnedAsync(instructorId, courseId, track: false, ct);
        const int size = 20;
        var query = _db.Enrollments.AsNoTracking().Where(e => e.CourseId == courseId && e.Course.InstructorProfileId == instructorId &&
            (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed));
        var total = await query.CountAsync(ct);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)size)));
        var rows = await query.OrderByDescending(e => e.EnrolledAtUtc).ThenBy(e => e.EnrollmentId)
            .Skip((page - 1) * size).Take(size)
            .Select(e => new InstructorStudentRowDto(e.Student.User.DisplayName, e.Status, e.EnrolledAtUtc)).ToListAsync(ct);
        return new InstructorRosterDto(courseId, course.Title, page, total, rows);
    }

    public async Task<IReadOnlyList<InstructorEarningsDto>> GetRecordedEarningsAsync(int instructorId, CancellationToken ct = default)
    {
        await EnsureApprovedInstructorAsync(instructorId, ct);
        // Use historical instructor snapshots, never current prices or course ownership.
        // The required Course navigation is deliberately not joined: deleted courses still have financial history.
        var credits = _db.OrderItems.AsNoTracking().Where(i => i.InstructorProfileId == instructorId &&
            (i.Order.Status == OrderStatus.Paid || i.Order.Status == OrderStatus.PartiallyRefunded || i.Order.Status == OrderStatus.Refunded))
            .Select(i => new { i.Order.Currency, Amount = i.InstructorEarning });
        var debits = _db.OrderItemRefunds.AsNoTracking().Where(r => r.OrderItem.InstructorProfileId == instructorId &&
            (r.OrderItem.Order.Status == OrderStatus.Paid || r.OrderItem.Order.Status == OrderStatus.PartiallyRefunded || r.OrderItem.Order.Status == OrderStatus.Refunded))
            .Select(r => new { r.OrderRefund.Currency, Amount = -r.InstructorEarningReversed });
        // Keep the SQL projection scalar; construct the record only after materialization.
        var totals = await credits.Concat(debits).GroupBy(x => x.Currency)
            .Select(g => new { Currency = g.Key, Amount = g.Sum(x => x.Amount) })
            .OrderBy(x => x.Currency).ToListAsync(ct);
        return totals.Select(x => new InstructorEarningsDto(x.Currency, x.Amount)).ToList();
    }

    public async Task<IReadOnlyList<CategoryOptionDto>> GetCategoriesAsync(CancellationToken ct = default) =>
        await _db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryOptionDto(c.CategoryId, c.Name))
            .ToListAsync(ct);

    public async Task<CourseDetailDto> GetOwnedAsync(int instructorId, int courseId, CancellationToken ct = default)
    {
        var c = await LoadOwnedAsync(instructorId, courseId, track: false, ct);
        return new CourseDetailDto(c.CourseId, c.Title, c.Description, c.CategoryId, c.Level, c.Price, c.Status, c.RowVersion, c.ShortDescription, c.Language, c.DescriptionIsFormatted, CourseThumbnailKey.IsValid(c.ThumbnailPath),
            await CourseEditingPolicy.HasHistoryAsync(_db, courseId, ct));
    }

    public async Task<int> CreateAsync(int instructorId, CourseEditRequest request, CancellationToken ct = default)
    {
        await EnsureApprovedInstructorAsync(instructorId, ct);
        await ValidateAsync(request, ct);

        var now = _clock.UtcNow;
        var course = new Course
        {
            InstructorProfileId = instructorId,
            CategoryId = request.CategoryId,
            Code = NewCode(),
            Slug = NewSlug(request.Title),
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            ShortDescription = NormalizeOptional(request.ShortDescription),
            Language = NormalizeOptional(request.Language),
            DescriptionIsFormatted = request.DescriptionIsFormatted,
            ThumbnailPath = request.NewThumbnailKey,
            Level = request.Level,
            Price = Math.Round(request.Price, 2),
            Status = CourseStatus.Draft,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        _db.Courses.Add(course);
        await _uow.SaveChangesAsync(ct);
        return course.CourseId;
    }

    public async Task UpdateDraftAsync(int instructorId, int courseId, CourseEditRequest request, byte[] rowVersion, CancellationToken ct = default)
    {
        var course = await LoadOwnedAsync(instructorId, courseId, track: true, ct);
        if (!CourseEditingPolicy.CanEditInformation(course.Status))
        {
            throw new ForbiddenException("Withdraw the pending submission or unpublish the course before editing its information.");
        }

        await ValidateAsync(request, ct);
        course.Title = request.Title.Trim();
        course.Description = request.Description.Trim();
        course.ShortDescription = NormalizeOptional(request.ShortDescription);
        course.Language = NormalizeOptional(request.Language);
        course.DescriptionIsFormatted = request.DescriptionIsFormatted;
        if (request.NewThumbnailKey is not null) course.ThumbnailPath = request.NewThumbnailKey;
        else if (request.RemoveThumbnail) course.ThumbnailPath = null;
        course.CategoryId = request.CategoryId;
        course.Level = request.Level;
        course.Price = Math.Round(request.Price, 2);
        course.UpdatedAtUtc = _clock.UtcNow;

        // Compare against the version the caller saw, not the version just loaded.
        _db.Entry(course).Property(c => c.RowVersion).OriginalValue = rowVersion;
        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException();
        }
    }

    private async Task EnsureApprovedInstructorAsync(int instructorId, CancellationToken ct)
    {
        OwnershipGuard.EnsureOwner(instructorId, _currentUser);
        var approved = await _db.InstructorProfiles.AsNoTracking()
            .AnyAsync(p => p.InstructorProfileId == instructorId && p.ApprovalStatus == InstructorApprovalStatus.Approved, ct);
        if (!approved)
        {
            throw new ForbiddenException("Only approved instructors can manage courses.");
        }
    }

    // The query filter scopes every lookup to the owner, so another instructor's course is indistinguishable from a missing one.
    private async Task<Course> LoadOwnedAsync(int instructorId, int courseId, bool track, CancellationToken ct)
    {
        await EnsureApprovedInstructorAsync(instructorId, ct);
        var query = _db.Courses.Where(c => c.CourseId == courseId && c.InstructorProfileId == instructorId);
        if (!track)
        {
            query = query.AsNoTracking();
        }
        return await query.FirstOrDefaultAsync(ct) ?? throw new NotFoundException();
    }

    private async Task ValidateAsync(CourseEditRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 256)
            throw new ValidationException("Title is required and must be at most 256 characters.");
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 5000)
            throw new ValidationException("Description is required and must be at most 5000 characters.");
        if (request.ShortDescription?.Trim().Length > 500)
            throw new ValidationException("Short description must be at most 500 characters.");
        if (!CourseLanguages.IsValid(request.Language))
            throw new ValidationException("Select a supported course language.");
        if (request.NewThumbnailKey is not null && (!CourseThumbnailKey.IsValid(request.NewThumbnailKey) || request.RemoveThumbnail))
            throw new ValidationException("Invalid thumbnail operation.");
        if (request.Price < 0 || request.Price > MaxPrice)
            throw new ValidationException($"Price must be between 0 and {MaxPrice:0}.");
        if (!Enum.IsDefined(request.Level))
            throw new ValidationException("Select a valid level.");
        if (!await _db.Categories.AnyAsync(c => c.CategoryId == request.CategoryId, ct))
            throw new ValidationException("Select a valid category.");
    }

    private static string? NormalizeOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string NewCode() => $"CRS-{Convert.ToHexString(RandomNumberGenerator.GetBytes(4))}";

    private static string NewSlug(string title)
    {
        var sb = new StringBuilder();
        foreach (var ch in title.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        var baseSlug = sb.ToString().Trim('-');
        if (baseSlug.Length > 50) baseSlug = baseSlug[..50].Trim('-');
        var suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
        return baseSlug.Length == 0 ? $"course-{suffix}" : $"{baseSlug}-{suffix}";
    }
}
