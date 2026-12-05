using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Common;
using EduHub.Services.Enrollments;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduHub.Services.Commerce;

/// <summary>ReplacedSessionIds are Stripe sessions of Pending orders this checkout expired. The caller expires them on Stripe after commit.</summary>
public sealed record CheckoutResult(int? OrderId, OrderStatus? Status, string? Error, IReadOnlyList<string>? ReplacedSessionIds = null);

/// <summary>Historical receipt. Prices are the frozen purchase-time snapshot; <see cref="CourseRemoved"/> reports soft deletion.</summary>
public sealed record OrderReceipt(
    int OrderId,
    string ReceiptNumber,
    OrderStatus Status,
    string Currency,
    decimal ListTotal,
    decimal DiscountTotal,
    decimal Total,
    decimal RefundedTotal,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc,
    IReadOnlyList<OrderReceiptLine> Lines);

public sealed record OrderReceiptLine(
    int CourseId,
    string CourseTitle,
    decimal ListPrice,
    decimal DiscountApplied,
    decimal PricePaid,
    bool CourseRemoved);

public sealed record OrderSummary(
    int OrderId,
    string ReceiptNumber,
    OrderStatus Status,
    string Currency,
    decimal Total,
    decimal RefundedTotal,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc);

/// <summary>Lightweight status read used by the checkout polling endpoint.</summary>
public sealed record OrderStatusSnapshot(int OrderId, string ReceiptNumber, OrderStatus Status, decimal RefundedTotal);

public interface IOrderService
{
    /// <summary>Turns the cart into an order. Zero-total carts are Paid and enrol immediately; others stay Pending (no live payments yet).</summary>
    Task<CheckoutResult> CreateOrderAsync(int studentId, CancellationToken ct = default);

    /// <summary>Returns the student's own order, or null when it does not exist or belongs to someone else (map to 404).</summary>
    Task<OrderReceipt?> GetOwnedReceiptAsync(int studentId, int orderId, CancellationToken ct = default);

    /// <summary>Resolves a receipt number to the student's own order id, or null (map to 404).</summary>
    Task<int?> FindOwnedOrderIdAsync(int studentId, string receiptNumber, CancellationToken ct = default);

    /// <summary>Returns the student's own order status, or null (map to 404).</summary>
    Task<OrderStatusSnapshot?> GetOwnedStatusAsync(int studentId, int orderId, CancellationToken ct = default);

    /// <summary>Newest first. Only the student's own orders.</summary>
    Task<PagedResult<OrderSummary>> ListOwnedOrdersAsync(int studentId, int page, int pageSize, CancellationToken ct = default);
}

public class OrderService : IOrderService
{
    // Pending checkout window (plan section 6): mirrored to Order.ExpiresAtUtc and CouponReservation.ExpiresAtUtc.
    private static readonly TimeSpan PendingWindow = TimeSpan.FromMinutes(31);

    private readonly ApplicationDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly CartPricer _pricer;
    private readonly IEnrollmentService _enrollments;
    private readonly string _currency;
    private readonly decimal _commissionPercent;

    public OrderService(ApplicationDbContext db, IUnitOfWork uow, IClock clock,
        CartPricer pricer, IEnrollmentService enrollments, IOptions<CommerceOptions> options)
    {
        _db = db;
        _uow = uow;
        _clock = clock;
        _pricer = pricer;
        _enrollments = enrollments;
        _currency = options.Value.Currency;
        _commissionPercent = options.Value.CommissionPercent;
    }

    public async Task<OrderReceipt?> GetOwnedReceiptAsync(int studentId, int orderId, CancellationToken ct = default)
    {
        // Authorised historical read: bypasses ONLY the named Course soft-delete filter so receipts still resolve
        // for removed courses. Ownership is in the predicate; any other caller gets null.
        var order = await _db.Orders.AsNoTracking()
            .IgnoreQueryFilters([CourseQueryFilters.SoftDelete])
            .Where(o => o.OrderId == orderId && o.StudentId == studentId)
            .Select(o => new
            {
                o.OrderId, o.ReceiptNumber, o.Status, o.Currency, o.ListTotal, o.DiscountTotal, o.Total,
                o.RefundedTotal, o.CreatedAtUtc, o.PaidAtUtc,
            })
            .FirstOrDefaultAsync(ct);
        if (order is null) return null;

        var lines = await _db.OrderItems.AsNoTracking()
            .IgnoreQueryFilters([CourseQueryFilters.SoftDelete])
            .Where(i => i.OrderId == orderId)
            .OrderBy(i => i.LineNumber)
            .Select(i => new OrderReceiptLine(i.CourseId, i.CourseTitle, i.ListPrice, i.DiscountApplied, i.PricePaid, i.Course.IsDeleted))
            .ToListAsync(ct);

        return new OrderReceipt(order.OrderId, order.ReceiptNumber, order.Status, order.Currency, order.ListTotal,
            order.DiscountTotal, order.Total, order.RefundedTotal, order.CreatedAtUtc, order.PaidAtUtc, lines);
    }

    public Task<int?> FindOwnedOrderIdAsync(int studentId, string receiptNumber, CancellationToken ct = default) =>
        _db.Orders.AsNoTracking()
            .Where(o => o.ReceiptNumber == receiptNumber && o.StudentId == studentId)
            .Select(o => (int?)o.OrderId)
            .FirstOrDefaultAsync(ct);

    public Task<OrderStatusSnapshot?> GetOwnedStatusAsync(int studentId, int orderId, CancellationToken ct = default) =>
        _db.Orders.AsNoTracking()
            .Where(o => o.OrderId == orderId && o.StudentId == studentId)
            .Select(o => new OrderStatusSnapshot(o.OrderId, o.ReceiptNumber, o.Status, o.RefundedTotal))
            .FirstOrDefaultAsync(ct);

    public async Task<PagedResult<OrderSummary>> ListOwnedOrdersAsync(int studentId, int page, int pageSize, CancellationToken ct = default)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        var query = _db.Orders.AsNoTracking().Where(o => o.StudentId == studentId);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(o => o.CreatedAtUtc).ThenByDescending(o => o.OrderId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(o => new OrderSummary(o.OrderId, o.ReceiptNumber, o.Status, o.Currency, o.Total, o.RefundedTotal, o.CreatedAtUtc, o.PaidAtUtc))
            .ToListAsync(ct);
        return new PagedResult<OrderSummary>(items, page, pageSize, total);
    }

    public async Task<CheckoutResult> CreateOrderAsync(int studentId, CancellationToken ct = default)
    {
        await _uow.BeginTransactionAsync(ct);
        try
        {
            // Prices are recomputed on the server inside the transaction; nothing from the browser is trusted.
            var quote = await _pricer.QuoteAsync(studentId, ct);
            var error = ValidateForCheckout(quote);
            if (error is not null)
            {
                await _uow.RollbackTransactionAsync(ct);
                return new CheckoutResult(null, null, error);
            }

            // Lock the quoted courses in stable order and revalidate before creating any order.
            // Authoring and unpublishing use the same lock; an outstanding paid order must exist before
            // the course can become editable, so its historical learning content remains protected.
            foreach (var line in quote.Lines.OrderBy(l => l.CourseId))
            {
                var current = await _db.Courses.FromSqlInterpolated($"SELECT * FROM dbo.Course WITH (UPDLOCK,HOLDLOCK) WHERE CourseId={line.CourseId}")
                    .AsNoTracking().Select(c => new { c.Status, c.Price, c.Title, c.InstructorProfileId })
                    .SingleOrDefaultAsync(ct);
                if (current is null || current.Status != CourseStatus.Published || current.Price != line.ListPrice ||
                    current.Title != line.Title || current.InstructorProfileId != line.InstructorProfileId ||
                    await _db.Enrollments.AnyAsync(e => e.CourseId == line.CourseId && e.StudentId == studentId &&
                        (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed), ct))
                {
                    await _uow.RollbackTransactionAsync(ct);
                    return new CheckoutResult(null, null, "A course changed or is no longer available. Review your cart and try again.");
                }
            }
            var result = await PlaceOrderAsync(studentId, quote, ct);
            await _uow.CommitTransactionAsync(ct);
            return result;
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }
    }

    private string? ValidateForCheckout(CartQuote quote)
    {
        if (quote.IsEmpty)
            return "Your cart is empty.";
        if (quote.HasUnavailableLines)
            return "Some courses in your cart are no longer available. Remove them to continue.";
        if (quote.CouponError is not null)
            return $"{quote.CouponError} Remove the coupon to continue.";
        // 0 < Total < minimum is rejected; the cart is kept so the student can add more courses.
        var minimum = CurrencyRules.MinimumCharge(_currency);
        if (quote.Total > 0m && quote.Total < minimum)
            return $"Your total is below the minimum charge of {minimum:0.00} {_currency}. Add courses to continue.";
        return null;
    }

    private async Task<CheckoutResult> PlaceOrderAsync(int studentId, CartQuote quote, CancellationToken ct)
    {
        var commission = await _db.Set<PlatformSetting>().Where(s => s.Id == PlatformSetting.CurrentId)
            .Select(s => (decimal?)s.CommissionPercent).SingleOrDefaultAsync(ct) ?? _commissionPercent;
        var now = _clock.UtcNow;
        var lines = quote.Lines.Where(l => l.IsAvailable).ToList();
        var isPaid = quote.Total == 0m;

        // A Pending order holds no payment, so it is expired (and its coupon hold released) before its replacement is
        // created. This also keeps the filtered unique index UX_Order_Student_Pending satisfied.
        var replacedSessions = await PendingOrderExpiry.ExpireAsync(_db,
            _db.Orders.Where(o => o.StudentId == studentId), ct);

        var order = new Order
        {
            ReceiptNumber = $"EH-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            StudentId = studentId,
            Status = isPaid ? OrderStatus.Paid : OrderStatus.Pending,
            ListTotal = quote.ListTotal,
            DiscountTotal = quote.DiscountTotal,
            Total = quote.Total,
            CouponCode = quote.CouponCode,
            Currency = _currency,
            CommissionPercent = commission,
            CreatedAtUtc = now,
            PaidAtUtc = isPaid ? now : null,
            ExpiresAtUtc = isPaid ? null : now + PendingWindow,
        };

        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            var (platformFee, instructorEarning) = FinancialSnapshot.Split(l.PricePaid, commission, _currency);
            order.Items.Add(new OrderItem
            {
                LineNumber = i + 1,
                CourseId = l.CourseId,
                CourseTitle = l.Title,
                ListPrice = l.ListPrice,
                DiscountApplied = l.DiscountApplied,
                PricePaid = l.PricePaid,
                InstructorProfileId = l.InstructorProfileId,
                CommissionPercent = commission,
                PlatformFee = platformFee,
                InstructorEarning = instructorEarning,
            });
        }
        _db.Orders.Add(order);

        if (quote.CouponCode is not null)
            await HoldOrConsumeCouponAsync(studentId, quote.CouponCode, order, isPaid, now, ct);

        // Cart changes only once the order is Paid (FR-PAY-09). A Pending checkout leaves the cart untouched.
        if (isPaid)
        {
            var purchasedIds = lines.Select(l => l.CourseId).ToList();
            var cart = await _db.Carts.Include(c => c.Items).FirstOrDefaultAsync(c => c.StudentId == studentId, ct);
            if (cart is not null)
            {
                // Only the purchased lines leave the cart; anything added during checkout stays.
                _db.CartItems.RemoveRange(cart.Items.Where(i => purchasedIds.Contains(i.CourseId)).ToList());
                cart.CouponCode = null;
                cart.UpdatedAtUtc = now;
            }
        }

        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("Your cart changed while checking out. Please review it and try again.");
        }
        catch (DbUpdateException ex) when (SqlErrors.IsUniqueViolation(ex))
        {
            // A concurrent checkout inserted a Pending order first (UX_Order_Student_Pending) or raced on another unique key.
            throw new ConflictException("A checkout for your account is already in progress. Please try again.");
        }

        // Enrol after the order is saved and before commit, so a failed enrolment rolls the whole order back.
        if (isPaid)
        {
            foreach (var l in lines)
                await _enrollments.GrantPaidAsync(order.OrderId, studentId, l.CourseId, l.Title, l.PricePaid, ct);
        }

        return new CheckoutResult(order.OrderId, order.Status, null, replacedSessions);
    }

    /// <summary>
    /// Atomic coupon usage (plan section 6). The conditional UPDATE succeeds only while the limit has room, counting
    /// holds from other checkouts. Paid orders consume the coupon now; Pending orders hold it until payment or expiry.
    /// </summary>
    private async Task HoldOrConsumeCouponAsync(int studentId, string couponCode, Order order, bool isPaid, DateTime now, CancellationToken ct)
    {
        var couponId = await _db.Coupons.AsNoTracking()
            .Where(c => c.Code == couponCode)
            .Select(c => c.CouponId)
            .FirstAsync(ct);

        var eligible = _db.Coupons
            .Where(c => c.CouponId == couponId && (c.UsageLimit == null || c.UsedCount + c.ReservedCount < c.UsageLimit));
        var updated = isPaid
            ? await eligible.ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, c => c.UsedCount + 1), ct)
            : await eligible.ExecuteUpdateAsync(s => s.SetProperty(c => c.ReservedCount, c => c.ReservedCount + 1), ct);
        if (updated == 0)
            throw new ConflictException("This coupon has just been fully used. Remove it to continue.");

        _db.CouponReservations.Add(new CouponReservation
        {
            CouponId = couponId,
            StudentId = studentId,
            Order = order,
            Status = isPaid ? CouponReservationStatus.Consumed : CouponReservationStatus.Held,
            ExpiresAtUtc = isPaid ? now : now + PendingWindow,
            CreatedAtUtc = now,
        });
    }

}
