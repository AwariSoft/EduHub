using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>Owns one migrated scratch database for the whole test class.</summary>
public sealed class PaymentSchemaFixture : IDisposable
{
    public ScratchDatabase Scratch { get; } = new();

    public PaymentSchemaFixture() => Scratch.MigrateTo();

    public void Dispose() => Scratch.Dispose();
}

/// <summary>
/// AddStripePaymentSchema and earlier: CHECK constraints, foreign keys, filtered unique indexes and RowVersion
/// concurrency, exercised against SQL Server. Rows are built with EF, then broken with raw SQL so that the
/// database rule (not EF validation) is what rejects them.
/// </summary>
public class PaymentSchemaConstraintTests(PaymentSchemaFixture fixture) : IClassFixture<PaymentSchemaFixture>
{
    private const int CheckViolation = 547;
    private const int UniqueViolation = 2601;
    private const int UniqueIndexViolation = 2627;

    private ApplicationDbContext Db() => fixture.Scratch.CreateContext();

    // ---- CHECK constraints ----

    [Fact]
    public async Task Order_Status_Rejects_Value_Outside_Known_States()
    {
        long orderId;
        await using (var db = Db())
        {
            var g = await CommerceFixtures.SeedGraphAsync(db);
            orderId = (await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid)).OrderId;
        }

        await using var write = Db();
        await AssertSqlErrorAsync(() => write.Database.ExecuteSqlRawAsync("UPDATE [Order] SET [Status] = 5 WHERE [OrderId] = {0}", orderId), CheckViolation);
    }

    [Fact]
    public async Task Order_Status_Accepts_PartiallyRefunded()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);

        await db.Database.ExecuteSqlRawAsync("UPDATE [Order] SET [Status] = 4 WHERE [OrderId] = {0}", order.OrderId);

        Assert.Equal((byte)4, await db.Database.SqlQueryRaw<byte>("SELECT [Status] AS [Value] FROM [Order] WHERE [OrderId] = {0}", order.OrderId).SingleAsync());
    }

    [Fact]
    public async Task Order_Refunded_Total_Cannot_Exceed_Total()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [Order] SET [RefundedTotal] = [Total] + 1 WHERE [OrderId] = {0}", order.OrderId), CheckViolation);
    }

    [Fact]
    public async Task Order_Commission_Percent_Is_Bounded()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [Order] SET [CommissionPercent] = 101 WHERE [OrderId] = {0}", order.OrderId), CheckViolation);
    }

    [Fact]
    public async Task OrderItem_Split_Must_Equal_PricePaid()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [OrderItem] SET [InstructorEarning] = 9 WHERE [OrderId] = {0}", order.OrderId), CheckViolation);
    }

    [Fact]
    public async Task OrderItem_Commission_Percent_Is_Bounded()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [OrderItem] SET [CommissionPercent] = -1 WHERE [OrderId] = {0}", order.OrderId), CheckViolation);
    }

    [Fact]
    public async Task Enrollment_Status_Rejects_Unknown_Value()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var enrollment = new Enrollment { StudentId = g.StudentId, CourseId = g.CourseId, Status = EnrollmentStatus.Active, PricePaid = 0m, EnrolledAtUtc = DateTime.UtcNow };
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [Enrollment] SET [Status] = 4 WHERE [EnrollmentId] = {0}", enrollment.EnrollmentId), CheckViolation);
    }

    [Fact]
    public async Task Enrollment_Revoked_Status_Requires_RevokedAt()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var enrollment = new Enrollment { StudentId = g.StudentId, CourseId = g.CourseId, Status = EnrollmentStatus.Active, PricePaid = 0m, EnrolledAtUtc = DateTime.UtcNow };
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [Enrollment] SET [Status] = 3 WHERE [EnrollmentId] = {0}", enrollment.EnrollmentId), CheckViolation);

        await db.Database.ExecuteSqlRawAsync("UPDATE [Enrollment] SET [Status] = 3, [RevokedAtUtc] = SYSUTCDATETIME() WHERE [EnrollmentId] = {0}", enrollment.EnrollmentId);
    }

    [Fact]
    public async Task Enrollment_NonRevoked_Status_Rejects_RevokedAt()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var enrollment = new Enrollment { StudentId = g.StudentId, CourseId = g.CourseId, Status = EnrollmentStatus.Active, PricePaid = 0m, EnrolledAtUtc = DateTime.UtcNow };
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [Enrollment] SET [RevokedAtUtc] = SYSUTCDATETIME() WHERE [EnrollmentId] = {0}", enrollment.EnrollmentId), CheckViolation);
    }

    [Fact]
    public async Task Coupon_Usage_Cannot_Exceed_Limit_Including_Reservations()
    {
        await using var db = Db();
        var coupon = await CommerceFixtures.AddCouponAsync(db, usageLimit: 2);

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync(
            "UPDATE [Coupon] SET [UsedCount] = 2, [ReservedCount] = 1 WHERE [CouponId] = {0}", coupon.CouponId), CheckViolation);

        await db.Database.ExecuteSqlRawAsync("UPDATE [Coupon] SET [UsedCount] = 2, [ReservedCount] = 0 WHERE [CouponId] = {0}", coupon.CouponId);
    }

    [Fact]
    public async Task Coupon_PerCourse_Scope_Requires_CourseId()
    {
        await using var db = Db();
        var coupon = await CommerceFixtures.AddCouponAsync(db);

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [Coupon] SET [Scope] = 1 WHERE [CouponId] = {0}", coupon.CouponId), CheckViolation);
    }

    [Fact]
    public async Task Coupon_DiscountPercent_Must_Be_Positive()
    {
        await using var db = Db();
        var coupon = await CommerceFixtures.AddCouponAsync(db);

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [Coupon] SET [DiscountPercent] = 0 WHERE [CouponId] = {0}", coupon.CouponId), CheckViolation);
    }

    [Fact]
    public async Task OrderRefund_Amount_Must_Be_Positive()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);
        db.OrderRefunds.Add(new OrderRefund { OrderId = order.OrderId, StripeRefundId = "re_" + CommerceFixtures.Tag(), Amount = 0m, Currency = "USD", CreatedAtUtc = DateTime.UtcNow });

        await AssertSqlErrorAsync(() => db.SaveChangesAsync(), CheckViolation);
    }

    [Fact]
    public async Task OrderItemRefund_Amount_Must_Be_Positive()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);
        var refund = new OrderRefund { OrderId = order.OrderId, StripeRefundId = "re_" + CommerceFixtures.Tag(), Amount = 1m, Currency = "USD", CreatedAtUtc = DateTime.UtcNow };
        db.OrderRefunds.Add(refund);
        await db.SaveChangesAsync();
        db.OrderItemRefunds.Add(new OrderItemRefund { OrderRefundId = refund.OrderRefundId, OrderItemId = order.Items[0].OrderItemId, Amount = 0m });

        await AssertSqlErrorAsync(() => db.SaveChangesAsync(), CheckViolation);
    }

    [Fact]
    public async Task StripeEvent_Attempts_Cannot_Be_Negative()
    {
        await using var db = Db();
        db.StripeEvents.Add(new StripeEvent { EventId = "evt_" + CommerceFixtures.Tag(), EventType = "checkout.session.completed", ReceivedAtUtc = DateTime.UtcNow, Attempts = -1 });

        await AssertSqlErrorAsync(() => db.SaveChangesAsync(), CheckViolation);
    }

    [Fact]
    public async Task CouponReservation_Status_Rejects_Unknown_Value()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Pending);
        var coupon = await CommerceFixtures.AddCouponAsync(db, usageLimit: 5);
        var reservation = new CouponReservation { CouponId = coupon.CouponId, StudentId = g.StudentId, OrderId = order.OrderId, Status = (CouponReservationStatus)0, ExpiresAtUtc = DateTime.UtcNow.AddMinutes(30), CreatedAtUtc = DateTime.UtcNow };
        db.CouponReservations.Add(reservation);
        await db.SaveChangesAsync();

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [CouponReservation] SET [Status] = 7 WHERE [CouponReservationId] = {0}", reservation.CouponReservationId), CheckViolation);
    }

    // ---- Foreign keys (NoAction): history cannot be deleted out from under the ledger ----

    [Fact]
    public async Task Course_With_Order_History_Cannot_Be_Hard_Deleted()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("DELETE FROM [Course] WHERE [CourseId] = {0}", g.CourseId), CheckViolation);
    }

    [Fact]
    public async Task Order_With_Refund_Cannot_Be_Deleted()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);
        db.OrderRefunds.Add(new OrderRefund { OrderId = order.OrderId, StripeRefundId = "re_" + CommerceFixtures.Tag(), Amount = 5m, Currency = "USD", CreatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("DELETE FROM [Order] WHERE [OrderId] = {0}", order.OrderId), CheckViolation);
    }

    // ---- Filtered and plain unique indexes ----

    [Fact]
    public async Task StripeSessionId_Is_Unique_When_Present()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var session = "cs_" + CommerceFixtures.Tag();
        await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid, session);

        await using var second = Db();
        await AssertSqlErrorAsync(() => CommerceFixtures.AddOrderAsync(second, g, OrderStatus.Paid, session), UniqueViolation, UniqueIndexViolation);
    }

    [Fact]
    public async Task Missing_StripeSessionId_Is_Not_Constrained_By_Filtered_Index()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);

        await using var second = Db();
        await CommerceFixtures.AddOrderAsync(second, g, OrderStatus.Paid);

        Assert.Equal(2, await second.Orders.CountAsync(o => o.StudentId == g.StudentId && o.Status == OrderStatus.Paid));
    }

    [Fact]
    public async Task Student_Can_Have_Only_One_Pending_Order()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Pending);

        await using var second = Db();
        await AssertSqlErrorAsync(() => CommerceFixtures.AddOrderAsync(second, g, OrderStatus.Pending), UniqueViolation, UniqueIndexViolation);
    }

    [Fact]
    public async Task Student_Pending_Order_Does_Not_Block_Paid_Orders()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Pending);

        await using var second = Db();
        await CommerceFixtures.AddOrderAsync(second, g, OrderStatus.Paid);
    }

    [Fact]
    public async Task Stripe_PaymentIntent_Is_Unique_When_Present()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var first = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);
        var second = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);
        var pi = "pi_" + CommerceFixtures.Tag();
        await db.Database.ExecuteSqlRawAsync("UPDATE [Order] SET [StripePaymentIntentId] = {0} WHERE [OrderId] = {1}", pi, first.OrderId);

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync("UPDATE [Order] SET [StripePaymentIntentId] = {0} WHERE [OrderId] = {1}", pi, second.OrderId), UniqueViolation, UniqueIndexViolation);
    }

    [Fact]
    public async Task StripeEvent_EventId_Is_Unique()
    {
        var eventId = "evt_" + CommerceFixtures.Tag();
        await using var db = Db();
        db.StripeEvents.Add(new StripeEvent { EventId = eventId, EventType = "payment_intent.succeeded", ReceivedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await using var second = Db();
        second.StripeEvents.Add(new StripeEvent { EventId = eventId, EventType = "payment_intent.succeeded", ReceivedAtUtc = DateTime.UtcNow });
        await AssertSqlErrorAsync(() => second.SaveChangesAsync(), UniqueViolation, UniqueIndexViolation);
    }

    [Fact]
    public async Task OrderRefund_StripeRefundId_Is_Unique()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);
        var reId = "re_" + CommerceFixtures.Tag();
        db.OrderRefunds.Add(new OrderRefund { OrderId = order.OrderId, StripeRefundId = reId, Amount = 1m, Currency = "USD", CreatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await using var second = Db();
        second.OrderRefunds.Add(new OrderRefund { OrderId = order.OrderId, StripeRefundId = reId, Amount = 1m, Currency = "USD", CreatedAtUtc = DateTime.UtcNow });
        await AssertSqlErrorAsync(() => second.SaveChangesAsync(), UniqueViolation, UniqueIndexViolation);
    }

    [Fact]
    public async Task CouponReservation_Allows_One_Per_Order()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Pending);
        var coupon = await CommerceFixtures.AddCouponAsync(db, usageLimit: 5);
        db.CouponReservations.Add(new CouponReservation { CouponId = coupon.CouponId, StudentId = g.StudentId, OrderId = order.OrderId, Status = (CouponReservationStatus)0, ExpiresAtUtc = DateTime.UtcNow.AddMinutes(30), CreatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await using var second = Db();
        second.CouponReservations.Add(new CouponReservation { CouponId = coupon.CouponId, StudentId = g.StudentId, OrderId = order.OrderId, Status = (CouponReservationStatus)0, ExpiresAtUtc = DateTime.UtcNow.AddMinutes(30), CreatedAtUtc = DateTime.UtcNow });
        await AssertSqlErrorAsync(() => second.SaveChangesAsync(), UniqueViolation, UniqueIndexViolation);
    }

    [Fact]
    public async Task OrderItem_LineNumber_Is_Unique_Per_Order()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);

        await AssertSqlErrorAsync(() => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO [OrderItem] ([OrderId],[LineNumber],[CourseId],[CourseTitle],[ListPrice],[DiscountApplied],[PricePaid],[InstructorProfileId],[CommissionPercent],[PlatformFee],[InstructorEarning]) " +
            "VALUES ({0},1,{1},'dup',10,0,10,{2},20,2,8)", order.OrderId, g.CourseId, g.InstructorId), UniqueViolation, UniqueIndexViolation);
    }

    [Fact]
    public async Task Enrollment_Is_Unique_Per_Student_And_Course()
    {
        await using var db = Db();
        var g = await CommerceFixtures.SeedGraphAsync(db);
        db.Enrollments.Add(new Enrollment { StudentId = g.StudentId, CourseId = g.CourseId, Status = EnrollmentStatus.Active, PricePaid = 0m, EnrolledAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await using var second = Db();
        second.Enrollments.Add(new Enrollment { StudentId = g.StudentId, CourseId = g.CourseId, Status = EnrollmentStatus.Active, PricePaid = 0m, EnrolledAtUtc = DateTime.UtcNow });
        await AssertSqlErrorAsync(() => second.SaveChangesAsync(), UniqueViolation, UniqueIndexViolation);
    }

    // ---- RowVersion concurrency ----

    [Fact]
    public async Task Order_RowVersion_Detects_Lost_Update()
    {
        long orderId;
        await using (var seed = Db())
        {
            var g = await CommerceFixtures.SeedGraphAsync(seed);
            orderId = (await CommerceFixtures.AddOrderAsync(seed, g, OrderStatus.Paid)).OrderId;
        }

        await using var first = Db();
        await using var second = Db();
        var a = await first.Orders.SingleAsync(o => o.OrderId == orderId);
        var b = await second.Orders.SingleAsync(o => o.OrderId == orderId);

        a.RefundedTotal = 1m;
        await first.SaveChangesAsync();

        b.RefundedTotal = 2m;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task Coupon_RowVersion_Detects_Lost_Update()
    {
        int couponId;
        await using (var seed = Db())
        {
            couponId = (await CommerceFixtures.AddCouponAsync(seed, usageLimit: 10)).CouponId;
        }

        await using var first = Db();
        await using var second = Db();
        var a = await first.Coupons.SingleAsync(c => c.CouponId == couponId);
        var b = await second.Coupons.SingleAsync(c => c.CouponId == couponId);

        a.UsedCount = 1;
        await first.SaveChangesAsync();

        b.UsedCount = 1;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    // ---- helpers ----

    /// <summary>
    /// Accepts a raw SqlException or the SqlException wrapped by EF's DbUpdateException.
    /// SQL Server reports a unique index violation as 2601 and a unique constraint violation as 2627,
    /// so unique checks pass both numbers.
    /// </summary>
    private static async Task AssertSqlErrorAsync(Func<Task> action, params int[] expectedNumbers)
    {
        var ex = await Assert.ThrowsAnyAsync<Exception>(action);
        var sql = ex as SqlException ?? ex.InnerException as SqlException;
        Assert.NotNull(sql);
        Assert.Contains(sql.Number, expectedNumbers);
    }
}
