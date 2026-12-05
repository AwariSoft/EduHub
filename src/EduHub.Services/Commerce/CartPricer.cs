using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Commerce.Pricing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduHub.Services.Commerce;

/// <summary>A cart line priced on the server. Unavailable lines are shown but excluded from totals.</summary>
public sealed record CartLineQuote(
    int CourseId,
    string Title,
    decimal ListPrice,
    decimal DiscountApplied,
    decimal PricePaid,
    bool IsAvailable,
    string? UnavailableReason,
    IReadOnlyList<PricingLine> Discounts,
    int InstructorProfileId);

public sealed record CartQuote(
    IReadOnlyList<CartLineQuote> Lines,
    string? CouponCode,
    string? CouponError,
    decimal ListTotal,
    decimal DiscountTotal,
    decimal Total)
{
    public bool IsEmpty => Lines.Count == 0;
    public bool HasUnavailableLines => Lines.Any(l => !l.IsAvailable);
}

/// <summary>Builds a server-side price quote for a student's cart. Browser-submitted prices are never read.</summary>
public sealed class CartPricer
{
    private readonly ApplicationDbContext _db;
    private readonly PricingEngine _engine;
    private readonly IClock _clock;
    private readonly string _currency;

    public CartPricer(ApplicationDbContext db, PricingEngine engine, IClock clock, IOptions<CommerceOptions> options)
    {
        _db = db;
        _engine = engine;
        _clock = clock;
        _currency = options.Value.Currency;
    }

    public async Task<CartQuote> QuoteAsync(int studentId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;

        // Named bypass keeps soft-deleted courses in the cart so they show as unavailable rather than vanishing.
        var rows = await _db.CartItems.IgnoreQueryFilters([CourseQueryFilters.SoftDelete]).AsNoTracking()
            .Where(i => i.Cart.StudentId == studentId)
            .OrderBy(i => i.AddedAtUtc).ThenBy(i => i.CartItemId)
            .Select(i => new
            {
                i.CourseId,
                i.Course.Title,
                i.Course.Price,
                i.Course.Status,
                i.Course.IsDeleted,
                i.Course.InstructorProfileId,
            })
            .ToListAsync(ct);

        var courseIds = rows.Select(r => r.CourseId).ToList();

        var enrolledIds = (await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && courseIds.Contains(e.CourseId)
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed))
            .Select(e => e.CourseId)
            .ToListAsync(ct)).ToHashSet();

        var promotions = await _db.Promotions.AsNoTracking()
            .Where(p => p.IsActive && p.StartDateUtc <= now && p.EndDateUtc >= now)
            .ToListAsync(ct);

        var lines = rows.Select(r => new
        {
            r.CourseId,
            r.Title,
            r.Price,
            r.InstructorProfileId,
            Reason = r.IsDeleted || r.Status != CourseStatus.Published ? "This course is no longer available."
                : r.InstructorProfileId == studentId ? "You cannot buy your own course."
                : enrolledIds.Contains(r.CourseId) ? "You already own this course."
                : null,
        }).ToList();

        var eligibleIds = lines.Where(l => l.Reason is null).Select(l => l.CourseId).ToList();

        var couponCode = await _db.Carts.AsNoTracking()
            .Where(c => c.StudentId == studentId)
            .Select(c => c.CouponCode)
            .FirstOrDefaultAsync(ct);

        Coupon? coupon = null;
        string? couponError = null;
        if (couponCode is not null)
        {
            var found = await _db.Coupons.AsNoTracking().FirstOrDefaultAsync(c => c.Code == couponCode, ct);
            var check = CouponValidator.Validate(found, eligibleIds, now);
            coupon = check.Coupon;
            couponError = check.Error;
        }

        var quoted = new List<CartLineQuote>();
        foreach (var l in lines)
        {
            if (l.Reason is not null)
            {
                quoted.Add(new CartLineQuote(l.CourseId, l.Title, l.Price, 0m, l.Price, false, l.Reason, [], l.InstructorProfileId));
                continue;
            }

            var breakdown = _engine.Price(new PricingContext(l.CourseId, l.Price, promotions, coupon, _currency));
            quoted.Add(new CartLineQuote(l.CourseId, l.Title, l.Price, breakdown.DiscountTotal,
                breakdown.FinalPrice, true, null, breakdown.Lines, l.InstructorProfileId));
        }

        var available = quoted.Where(q => q.IsAvailable).ToList();
        return new CartQuote(
            quoted,
            couponCode,
            couponError,
            available.Sum(q => q.ListPrice),
            available.Sum(q => q.DiscountApplied),
            available.Sum(q => q.PricePaid));
    }
}
