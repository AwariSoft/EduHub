using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>
/// Regression guard for EF warning 10622 (required navigation to a soft-deleted principal under a query filter).
/// Historical order items must stay readable after their course is soft-deleted. Slice 3 owns the fix.
/// </summary>
public class SoftDeleteHistoryTests(PaymentSchemaFixture fixture) : IClassFixture<PaymentSchemaFixture>
{
    private ApplicationDbContext Db() => fixture.Scratch.CreateContext();

    [Fact]
    public async Task Order_Items_Remain_Readable_After_Course_Soft_Delete()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var order = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Paid);

        var course = await seed.Courses.IgnoreQueryFilters().SingleAsync(c => c.CourseId == g.CourseId);
        course.IsDeleted = true;
        await seed.SaveChangesAsync();

        await using var read = Db();
        var loaded = await read.Orders.Include(o => o.Items).SingleAsync(o => o.OrderId == order.OrderId);

        Assert.Single(loaded.Items);
        Assert.Equal(g.CourseId, loaded.Items.Single().CourseId);
    }

    /// <summary>
    /// Characterises the raw EF 10622 behaviour that Option C accepts: a plain Include of the required
    /// OrderItem.Course navigation is filtered by Course.SoftDelete, so the item drops out of the raw query.
    /// Application code must use the named bypass (see OrderService.GetOwnedReceiptAsync) to read it.
    /// </summary>
    [Fact(DisplayName = "Characterisation EF10622: raw OrderItem.Course include drops the item after soft delete")]
    [Trait("Category", "Characterization_EF10622")]
    public async Task Raw_Order_Item_Course_Include_Excludes_Item_After_Course_Soft_Delete()
    {
        await using var seed = Db();
        var g = await CommerceFixtures.SeedGraphAsync(seed);
        var order = await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Paid);

        var course = await seed.Courses.IgnoreQueryFilters().SingleAsync(c => c.CourseId == g.CourseId);
        course.IsDeleted = true;
        await seed.SaveChangesAsync();

        await using var read = Db();
        var items = await read.OrderItems.Include(oi => oi.Course)
            .Where(oi => oi.OrderId == order.OrderId)
            .ToListAsync();

        Assert.Empty(items);

        // The row itself is intact; only the filtered required navigation hides it.
        await using var named = Db();
        var historical = await named.OrderItems.IgnoreQueryFilters([CourseQueryFilters.SoftDelete])
            .Include(oi => oi.Course)
            .SingleAsync(oi => oi.OrderId == order.OrderId);
        Assert.Equal(g.CourseId, historical.CourseId);
    }
}
