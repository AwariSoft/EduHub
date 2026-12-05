using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Commerce;

/// <summary>
/// Shared expire-and-release for Pending orders. Each step is conditional, so a concurrent request that already
/// expired an order or released a hold changes zero rows and the coupon count is never decremented twice.
/// </summary>
internal static class PendingOrderExpiry
{
    /// <summary>Expires each Pending order matching <paramref name="pending"/> and releases its held coupon.
    /// Returns the Stripe session IDs of orders this call expired, for the caller to expire after commit.</summary>
    public static async Task<List<string>> ExpireAsync(ApplicationDbContext db, IQueryable<Order> pending, CancellationToken ct)
    {
        var candidates = await pending
            .AsNoTracking()
            .Where(o => o.Status == OrderStatus.Pending)
            .Select(o => new { o.OrderId, o.StripeSessionId })
            .ToListAsync(ct);

        var sessions = new List<string>();
        foreach (var candidate in candidates)
        {
            var expired = await db.Orders
                .Where(o => o.OrderId == candidate.OrderId && o.Status == OrderStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Expired), ct);
            if (expired == 0)
                continue;

            await ReleaseHoldsAsync(db, candidate.OrderId, ct);
            if (candidate.StripeSessionId is not null)
                sessions.Add(candidate.StripeSessionId);
        }
        return sessions;
    }

    /// <summary>Releases every still-Held reservation for the order, decrementing the coupon's ReservedCount once per release.</summary>
    public static async Task ReleaseHoldsAsync(ApplicationDbContext db, int orderId, CancellationToken ct)
    {
        var holds = await db.CouponReservations
            .AsNoTracking()
            .Where(r => r.OrderId == orderId && r.Status == CouponReservationStatus.Held)
            .Select(r => new { r.CouponReservationId, r.CouponId })
            .ToListAsync(ct);

        foreach (var hold in holds)
        {
            var released = await db.CouponReservations
                .Where(r => r.CouponReservationId == hold.CouponReservationId && r.Status == CouponReservationStatus.Held)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, CouponReservationStatus.Released), ct);
            if (released == 1)
            {
                await db.Coupons
                    .Where(c => c.CouponId == hold.CouponId)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.ReservedCount, c => c.ReservedCount - 1), ct);
            }
        }
    }
}
