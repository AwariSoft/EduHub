using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Commerce;
using EduHub.Services.Commerce.Pricing;
using EduHub.Services.Enrollments;
using EduHub.Services.Events;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>Purchase-time snapshots and checkout rules for OrderService, exercised against SQL Server with no Stripe calls.</summary>
public class CheckoutSnapshotTests(PaymentSchemaFixture fixture) : IClassFixture<PaymentSchemaFixture>
{
    // Anchored to real time: CommerceFixtures builds coupon windows from DateTime.UtcNow, so a fixed past date would
    // place every coupon in the future. Assertions below are relative to Start, so they stay deterministic.
    private static readonly DateTime Start = DateTime.UtcNow;

    private sealed class FixedClock(DateTime now) : IClock
    {
        public DateTime UtcNow { get; } = now;
    }

    private sealed class NoOpEvents : IEventPublisher
    {
        public Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default) where TEvent : IDomainEvent => Task.CompletedTask;
    }

    /// <summary>Enrolment that always fails after the order is saved, to prove the whole checkout rolls back.</summary>
    private sealed class ThrowingEnrollments : IEnrollmentService
    {
        public Task<EnrollmentResult> EnrollFreeAsync(int studentId, int courseId, CancellationToken ct = default) => throw new InvalidOperationException("boom");
        public Task<bool> IsEnrolledAsync(int studentId, int courseId, CancellationToken ct = default) => Task.FromResult(false);
        public Task<EnrollmentResult> GrantPaidAsync(int orderId, int studentId, int courseId, string courseTitle, decimal pricePaid, CancellationToken ct = default) =>
            throw new InvalidOperationException("enrolment failed");
    }

    private ApplicationDbContext Db() => fixture.Scratch.CreateContext();

    private static OrderService Build(ApplicationDbContext db, decimal commission = 20m, string currency = "USD", IEnrollmentService? enrollments = null)
    {
        var clock = new FixedClock(Start);
        var options = Options.Create(new CommerceOptions { CommissionPercent = commission, Currency = currency });
        var uow = new UnitOfWork(db);
        var engine = new PricingEngine([new PromotionStrategy(), new CouponStrategy()]);
        var pricer = new CartPricer(db, engine, clock, options);
        var grants = enrollments ?? new EnrollmentService(db, uow, clock, new NoOpEvents());
        return new OrderService(db, uow, clock, pricer, grants, options);
    }

    private static async Task<GraphIds> SeedPublishedCourseAsync(ApplicationDbContext db, decimal price)
    {
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var course = await db.Courses.IgnoreQueryFilters().SingleAsync(c => c.CourseId == g.CourseId);
        course.Status = CourseStatus.Published;
        course.Price = price;
        await db.SaveChangesAsync();
        return g;
    }

    /// <summary>Adds a published course owned by a second approved instructor, returning its CourseId and the instructor's id.</summary>
    private static async Task<(int CourseId, int InstructorId)> AddSecondInstructorCourseAsync(ApplicationDbContext db, GraphIds g, decimal price)
    {
        var tag = CommerceFixtures.Tag();
        var user = new ApplicationUser { UserName = $"j{tag}@eduhub.test", Email = $"j{tag}@eduhub.test", DisplayName = "Second", CreatedAtUtc = Start };
        db.ApplicationUsers.Add(user);
        await db.SaveChangesAsync();
        db.InstructorProfiles.Add(new InstructorProfile { InstructorProfileId = user.Id, ApprovalStatus = InstructorApprovalStatus.Approved, AppliedAtUtc = Start });
        var course = new Course
        {
            InstructorProfileId = user.Id,
            CategoryId = g.CategoryId,
            Code = $"C{tag}",
            Slug = $"course-{tag}",
            Title = $"Second {tag}",
            Description = "Test description",
            Price = price,
            Status = CourseStatus.Published,
            CreatedAtUtc = Start,
            UpdatedAtUtc = Start,
        };
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        return (course.CourseId, user.Id);
    }

    private static async Task AddToCartAsync(ApplicationDbContext db, int studentId, string? couponCode, params int[] courseIds)
    {
        var cart = new Cart { StudentId = studentId, CouponCode = couponCode, UpdatedAtUtc = Start };
        db.Carts.Add(cart);
        foreach (var courseId in courseIds)
            db.CartItems.Add(new CartItem { Cart = cart, CourseId = courseId, AddedAtUtc = Start });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Zero_total_checkout_is_paid_with_zero_split_and_enrols_immediately()
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 10m);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5, discountPercent: 100m);
        await AddToCartAsync(seed, g.StudentId, coupon.Code, g.CourseId);

        await using var db = Db();
        var result = await Build(db).CreateOrderAsync(g.StudentId);

        Assert.Null(result.Error);
        Assert.Equal(OrderStatus.Paid, result.Status);

        await using var read = Db();
        var order = await read.Orders.Include(o => o.Items).SingleAsync(o => o.OrderId == result.OrderId);
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(0m, order.Total);
        Assert.Equal(10m, order.DiscountTotal);
        Assert.Equal("USD", order.Currency);
        Assert.Equal(20m, order.CommissionPercent);
        Assert.Null(order.ExpiresAtUtc);
        Assert.NotNull(order.PaidAtUtc);

        var item = Assert.Single(order.Items);
        Assert.Equal(g.InstructorId, item.InstructorProfileId);
        Assert.Equal(20m, item.CommissionPercent);
        Assert.Equal(0m, item.PlatformFee);
        Assert.Equal(0m, item.InstructorEarning);
        Assert.Equal(0m, item.PricePaid);

        var enrollment = await read.Enrollments.SingleAsync(e => e.StudentId == g.StudentId && e.CourseId == g.CourseId);
        Assert.Equal(EnrollmentStatus.Active, enrollment.Status);
        Assert.Equal(order.OrderId, enrollment.OrderId);

        var consumed = await read.Coupons.SingleAsync(c => c.CouponId == coupon.CouponId);
        Assert.Equal(1, consumed.UsedCount);
        Assert.Equal(0, consumed.ReservedCount);
        var hold = await read.CouponReservations.SingleAsync(r => r.OrderId == order.OrderId);
        Assert.Equal(CouponReservationStatus.Consumed, hold.Status);

        Assert.Empty(await read.CartItems.Where(i => i.Cart.StudentId == g.StudentId).ToListAsync());
    }

    [Fact]
    public async Task Pending_checkout_snapshots_currency_commission_and_expiry_without_calling_stripe()
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 10m);
        await AddToCartAsync(seed, g.StudentId, null, g.CourseId);

        await using var db = Db();
        var result = await Build(db).CreateOrderAsync(g.StudentId);
        Assert.Equal(OrderStatus.Pending, result.Status);

        await using var read = Db();
        var order = await read.Orders.Include(o => o.Items).SingleAsync(o => o.OrderId == result.OrderId);
        Assert.Equal(10m, order.Total);
        Assert.Equal("USD", order.Currency);
        Assert.Equal(20m, order.CommissionPercent);
        Assert.Equal(Start.AddMinutes(31), order.ExpiresAtUtc);
        Assert.Null(order.StripeSessionId);

        var item = Assert.Single(order.Items);
        Assert.Equal(2m, item.PlatformFee);
        Assert.Equal(8m, item.InstructorEarning);

        // Enrolment and cart clearing wait for payment confirmation.
        Assert.False(await read.Enrollments.AnyAsync(e => e.StudentId == g.StudentId));
        Assert.Single(await read.CartItems.Where(i => i.Cart.StudentId == g.StudentId).ToListAsync());
    }

    [Fact]
    public async Task Discounted_pending_order_snapshots_discounted_price_and_holds_the_coupon()
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 10m);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5, discountPercent: 10m);
        await AddToCartAsync(seed, g.StudentId, coupon.Code, g.CourseId);

        await using var db = Db();
        var result = await Build(db).CreateOrderAsync(g.StudentId);

        await using var read = Db();
        var order = await read.Orders.Include(o => o.Items).SingleAsync(o => o.OrderId == result.OrderId);
        Assert.Equal(9m, order.Total);
        Assert.Equal(1m, order.DiscountTotal);

        var item = Assert.Single(order.Items);
        Assert.Equal(9m, item.PricePaid);
        Assert.Equal(1.8m, item.PlatformFee);
        Assert.Equal(7.2m, item.InstructorEarning);

        var held = await read.Coupons.SingleAsync(c => c.CouponId == coupon.CouponId);
        Assert.Equal(0, held.UsedCount);
        Assert.Equal(1, held.ReservedCount);
        var hold = await read.CouponReservations.SingleAsync(r => r.OrderId == order.OrderId);
        Assert.Equal(CouponReservationStatus.Held, hold.Status);
        Assert.Equal(Start.AddMinutes(31), hold.ExpiresAtUtc);
    }

    [Fact]
    public async Task Multi_instructor_order_snapshots_each_instructor_separately()
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 10m);
        var second = await AddSecondInstructorCourseAsync(seed, g, 20m);
        await AddToCartAsync(seed, g.StudentId, null, g.CourseId, second.CourseId);

        await using var db = Db();
        var result = await Build(db).CreateOrderAsync(g.StudentId);

        await using var read = Db();
        var order = await read.Orders.Include(o => o.Items).SingleAsync(o => o.OrderId == result.OrderId);
        Assert.Equal(30m, order.Total);
        Assert.Equal(2, order.Items.Count);

        var first = order.Items.Single(i => i.CourseId == g.CourseId);
        var other = order.Items.Single(i => i.CourseId == second.CourseId);
        Assert.Equal(g.InstructorId, first.InstructorProfileId);
        Assert.Equal(second.InstructorId, other.InstructorProfileId);
        Assert.Equal((2m, 8m), (first.PlatformFee, first.InstructorEarning));
        Assert.Equal((4m, 16m), (other.PlatformFee, other.InstructorEarning));
    }

    [Fact]
    public async Task Rounding_is_applied_per_line_and_the_split_sums_to_price_paid()
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 9.99m);
        await AddToCartAsync(seed, g.StudentId, null, g.CourseId);

        await using var db = Db();
        var result = await Build(db).CreateOrderAsync(g.StudentId);

        await using var read = Db();
        var item = await read.OrderItems.SingleAsync(i => i.OrderId == result.OrderId);
        // 9.99 * 20% = 1.998 -> fee 2.00 (minor-unit rounding); earning takes the remainder.
        Assert.Equal(2.00m, item.PlatformFee);
        Assert.Equal(7.99m, item.InstructorEarning);
        Assert.Equal(item.PricePaid, item.PlatformFee + item.InstructorEarning);
    }

    [Fact]
    public async Task Commission_change_does_not_rewrite_historical_snapshots()
    {
        await using var seed = Db();
        var first = await SeedPublishedCourseAsync(seed, 10m);
        await AddToCartAsync(seed, first.StudentId, null, first.CourseId);
        await using var db1 = Db();
        var oldOrder = (await Build(db1, commission: 20m).CreateOrderAsync(first.StudentId)).OrderId!.Value;

        // A later checkout by another student uses a different configured commission.
        var later = await SeedPublishedCourseAsync(seed, 10m);
        await AddToCartAsync(seed, later.StudentId, null, later.CourseId);
        await using var db2 = Db();
        var newOrder = (await Build(db2, commission: 35m).CreateOrderAsync(later.StudentId)).OrderId!.Value;

        await using var read = Db();
        var historical = await read.OrderItems.SingleAsync(i => i.OrderId == oldOrder);
        Assert.Equal(20m, historical.CommissionPercent);
        Assert.Equal(2m, historical.PlatformFee);
        Assert.Equal(8m, historical.InstructorEarning);

        var current = await read.OrderItems.SingleAsync(i => i.OrderId == newOrder);
        Assert.Equal(35m, current.CommissionPercent);
        Assert.Equal(3.5m, current.PlatformFee);
        Assert.Equal(6.5m, current.InstructorEarning);
    }

    [Fact]
    public async Task Failed_enrolment_rolls_back_the_order_coupon_and_cart()
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 10m);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5, discountPercent: 100m);
        await AddToCartAsync(seed, g.StudentId, coupon.Code, g.CourseId);

        await using var db = Db();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Build(db, enrollments: new ThrowingEnrollments()).CreateOrderAsync(g.StudentId));

        await using var read = Db();
        Assert.False(await read.Orders.AnyAsync(o => o.StudentId == g.StudentId));
        Assert.False(await read.CouponReservations.AnyAsync(r => r.StudentId == g.StudentId));
        Assert.Equal(0, (await read.Coupons.SingleAsync(c => c.CouponId == coupon.CouponId)).UsedCount);
        Assert.Single(await read.CartItems.Where(i => i.Cart.StudentId == g.StudentId).ToListAsync());
    }

    [Fact]
    public async Task Duplicate_pending_checkout_replaces_the_first_order_and_releases_its_hold()
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 10m);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 5, discountPercent: 10m);
        await AddToCartAsync(seed, g.StudentId, coupon.Code, g.CourseId);

        await using var first = Db();
        var firstId = (await Build(first).CreateOrderAsync(g.StudentId)).OrderId!.Value;

        await using var second = Db();
        var secondResult = await Build(second).CreateOrderAsync(g.StudentId);
        Assert.Equal(OrderStatus.Pending, secondResult.Status);

        await using var read = Db();
        Assert.Equal(OrderStatus.Expired, (await read.Orders.SingleAsync(o => o.OrderId == firstId)).Status);
        Assert.Equal(CouponReservationStatus.Released, (await read.CouponReservations.SingleAsync(r => r.OrderId == firstId)).Status);
        Assert.Equal(CouponReservationStatus.Held, (await read.CouponReservations.SingleAsync(r => r.OrderId == secondResult.OrderId)).Status);

        Assert.Equal(1, await read.Orders.CountAsync(o => o.StudentId == g.StudentId && o.Status == OrderStatus.Pending));
        // One live hold only: the replaced order's hold was released before the new one was taken.
        Assert.Equal(1, (await read.Coupons.SingleAsync(c => c.CouponId == coupon.CouponId)).ReservedCount);
    }

    [Fact]
    public async Task Total_below_minimum_charge_is_rejected_and_the_cart_is_kept()
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 0.40m);
        await AddToCartAsync(seed, g.StudentId, null, g.CourseId);

        await using var db = Db();
        var result = await Build(db).CreateOrderAsync(g.StudentId);

        Assert.Null(result.OrderId);
        Assert.Contains("minimum charge", result.Error);

        await using var read = Db();
        Assert.False(await read.Orders.AnyAsync(o => o.StudentId == g.StudentId));
        Assert.Single(await read.CartItems.Where(i => i.Cart.StudentId == g.StudentId).ToListAsync());
    }

    [Fact]
    public async Task Coupon_already_used_up_is_rejected_at_quote_time()
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 10m);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 1, discountPercent: 10m);
        coupon.UsedCount = 1;
        await seed.SaveChangesAsync();
        await AddToCartAsync(seed, g.StudentId, coupon.Code, g.CourseId);

        await using var db = Db();
        var result = await Build(db).CreateOrderAsync(g.StudentId);

        Assert.Null(result.OrderId);
        Assert.Contains("fully used", result.Error);
    }

    [Fact]
    public async Task Coupon_reserved_by_another_checkout_is_rejected_atomically()
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 10m);
        var coupon = await CommerceFixtures.AddCouponAsync(seed, usageLimit: 1, discountPercent: 10m);
        // Quote-time validation sees UsedCount only; the other checkout's hold is caught by the conditional UPDATE.
        coupon.ReservedCount = 1;
        await seed.SaveChangesAsync();
        await AddToCartAsync(seed, g.StudentId, coupon.Code, g.CourseId);

        await using var db = Db();
        await Assert.ThrowsAsync<ConflictException>(() => Build(db).CreateOrderAsync(g.StudentId));

        await using var read = Db();
        Assert.False(await read.Orders.AnyAsync(o => o.StudentId == g.StudentId));
        Assert.Equal(1, (await read.Coupons.SingleAsync(c => c.CouponId == coupon.CouponId)).ReservedCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unavailable_or_soft_deleted_course_cannot_be_purchased(bool softDeleted)
    {
        await using var seed = Db();
        var g = await SeedPublishedCourseAsync(seed, 10m);
        var course = await seed.Courses.IgnoreQueryFilters().SingleAsync(c => c.CourseId == g.CourseId);
        if (softDeleted) course.IsDeleted = true;
        else course.Status = CourseStatus.Draft;
        await seed.SaveChangesAsync();
        await AddToCartAsync(seed, g.StudentId, null, g.CourseId);

        await using var db = Db();
        var result = await Build(db).CreateOrderAsync(g.StudentId);

        Assert.Null(result.OrderId);
        Assert.Contains("no longer available", result.Error);

        await using var read = Db();
        Assert.False(await read.Orders.AnyAsync(o => o.StudentId == g.StudentId));
        Assert.False(await read.Enrollments.AnyAsync(e => e.StudentId == g.StudentId));
    }
}
