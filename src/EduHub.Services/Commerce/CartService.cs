using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Enrollments;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Commerce;

public sealed record CouponResult(bool Succeeded, string? Error);

public interface ICartService
{
    Task<CartQuote> GetQuoteAsync(int studentId, CancellationToken ct = default);

    /// <summary>Adds a published course. Idempotent: adding a course already in the cart is a no-op.</summary>
    Task AddCourseAsync(int studentId, int courseId, CancellationToken ct = default);

    Task RemoveCourseAsync(int studentId, int courseId, CancellationToken ct = default);

    /// <summary>Applies one coupon, replacing any previous one. Invalid codes return a result, not an exception.</summary>
    Task<CouponResult> ApplyCouponAsync(int studentId, string? code, CancellationToken ct = default);

    Task RemoveCouponAsync(int studentId, CancellationToken ct = default);
}

public class CartService : ICartService
{
    private readonly ApplicationDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IEnrollmentService _enrollments;
    private readonly CartPricer _pricer;

    public CartService(ApplicationDbContext db, IUnitOfWork uow, IClock clock,
        IEnrollmentService enrollments, CartPricer pricer)
    {
        _db = db;
        _uow = uow;
        _clock = clock;
        _enrollments = enrollments;
        _pricer = pricer;
    }

    public Task<CartQuote> GetQuoteAsync(int studentId, CancellationToken ct = default) =>
        _pricer.QuoteAsync(studentId, ct);

    public async Task AddCourseAsync(int studentId, int courseId, CancellationToken ct = default)
    {
        // Soft-deleted courses are excluded by the query filter, so they return NotFound.
        var course = await _db.Courses.AsNoTracking()
            .Where(c => c.CourseId == courseId)
            .Select(c => new { c.Status, c.InstructorProfileId })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException();

        if (course.Status != CourseStatus.Published)
            throw new NotFoundException();
        if (course.InstructorProfileId == studentId)
            throw new ForbiddenException("You cannot buy your own course.");
        if (await _enrollments.IsEnrolledAsync(studentId, courseId, ct))
            throw new ConflictException("You already own this course.");

        var cartId = await EnsureCartAsync(studentId, ct);
        if (await CartHasCourseAsync(cartId, courseId, ct))
            return;

        var item = new CartItem { CartId = cartId, CourseId = courseId, AddedAtUtc = _clock.UtcNow };
        _db.CartItems.Add(item);
        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A concurrent request added the same course (UX_CartItem_Cart_Course): treat as idempotent.
            _db.Entry(item).State = EntityState.Detached;
            if (await CartHasCourseAsync(cartId, courseId, ct))
                return;
            throw;
        }
    }

    public async Task RemoveCourseAsync(int studentId, int courseId, CancellationToken ct = default)
    {
        // Scoped to the caller's own cart, so another student's item is never touched.
        var items = await _db.CartItems
            .Where(i => i.Cart.StudentId == studentId && i.CourseId == courseId)
            .ToListAsync(ct);
        if (items.Count == 0)
            return;

        _db.CartItems.RemoveRange(items);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task<CouponResult> ApplyCouponAsync(int studentId, string? code, CancellationToken ct = default)
    {
        var normalized = CouponValidator.Normalize(code);
        if (normalized is null)
            return new CouponResult(false, "Enter a coupon code.");

        var quote = await _pricer.QuoteAsync(studentId, ct);
        var eligibleIds = quote.Lines.Where(l => l.IsAvailable).Select(l => l.CourseId).ToList();
        if (eligibleIds.Count == 0)
            return new CouponResult(false, "Add a course to your cart before applying a coupon.");

        var coupon = await _db.Coupons.AsNoTracking().FirstOrDefaultAsync(c => c.Code == normalized, ct);
        var check = CouponValidator.Validate(coupon, eligibleIds, _clock.UtcNow);
        if (check.Error is not null)
            return new CouponResult(false, check.Error);

        var cart = await _db.Carts.FirstOrDefaultAsync(c => c.StudentId == studentId, ct);
        if (cart is null)
            return new CouponResult(false, "Add a course to your cart before applying a coupon.");

        cart.CouponCode = normalized;
        cart.UpdatedAtUtc = _clock.UtcNow;
        await _uow.SaveChangesAsync(ct);
        return new CouponResult(true, null);
    }

    public async Task RemoveCouponAsync(int studentId, CancellationToken ct = default)
    {
        var cart = await _db.Carts.FirstOrDefaultAsync(c => c.StudentId == studentId, ct);
        if (cart is null || cart.CouponCode is null)
            return;

        cart.CouponCode = null;
        cart.UpdatedAtUtc = _clock.UtcNow;
        await _uow.SaveChangesAsync(ct);
    }

    private async Task<int> EnsureCartAsync(int studentId, CancellationToken ct)
    {
        var existing = await FindCartIdAsync(studentId, ct);
        if (existing is int id)
            return id;

        var cart = new Cart { StudentId = studentId, UpdatedAtUtc = _clock.UtcNow };
        _db.Carts.Add(cart);
        try
        {
            await _uow.SaveChangesAsync(ct);
            return cart.CartId;
        }
        catch (DbUpdateException)
        {
            // A concurrent request created the cart first (UX_Cart_StudentId).
            _db.Entry(cart).State = EntityState.Detached;
            return await FindCartIdAsync(studentId, ct)
                ?? throw new ConflictException("Your cart could not be created. Please try again.");
        }
    }

    private Task<int?> FindCartIdAsync(int studentId, CancellationToken ct) =>
        _db.Carts.AsNoTracking()
            .Where(c => c.StudentId == studentId)
            .Select(c => (int?)c.CartId)
            .FirstOrDefaultAsync(ct);

    private Task<bool> CartHasCourseAsync(int cartId, int courseId, CancellationToken ct) =>
        _db.CartItems.AnyAsync(i => i.CartId == cartId && i.CourseId == courseId, ct);
}
