using EduHub.Data.Entities;
using EduHub.Data;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>
/// Populated legacy scratch database: migrate to AddCommerce, insert pre-Stripe rows with raw SQL,
/// then migrate to the current head and verify the hand-written backfill.
/// Each test owns a fresh GUID-named database, so EduHub_Dev is never referenced.
/// </summary>
public class LegacyMigrationTests
{
    private const string PreStripeMigration = "20261127224558_AddCommerce";

    private sealed record Snapshot(
        int Orders, int Items, int Enrollments, int Coupons,
        decimal OrderTotal, decimal ItemPaid, decimal EnrollmentPaid, int CouponUsed);

    [Fact]
    public async Task Populated_Legacy_Data_Migrates_To_Head_And_Preserves_Financial_Records()
    {
        using var scratch = new ScratchDatabase();
        scratch.MigrateTo(PreStripeMigration);

        await using (var seed = scratch.CreateContext())
        {
            var a = await SeedLegacyGraphAsync(seed);
            var b = await SeedLegacyGraphAsync(seed);
            var now = DateTime.UtcNow;

            // Student A: two Pending checkouts. Only the newest open one may survive as Pending.
            await InsertLegacyOrderAsync(seed, a.StudentId, a.CourseId, status: 0, price: 10m, couponCode: null, createdUtc: now.AddHours(-2));
            await InsertLegacyOrderAsync(seed, a.StudentId, a.CourseId, status: 0, price: 12m, couponCode: null, createdUtc: now.AddHours(-1));
            // Student A: a Paid historical order with a coupon.
            await InsertLegacyOrderAsync(seed, a.StudentId, a.CourseId, status: 1, price: 25m, couponCode: "LEGACY10", createdUtc: now.AddHours(-3));
            // Student B: a single Pending checkout, which must NOT be expired.
            await InsertLegacyOrderAsync(seed, b.StudentId, b.CourseId, status: 0, price: 9m, couponCode: null, createdUtc: now.AddHours(-1));

            await seed.Database.ExecuteSqlRawAsync(
                "INSERT INTO [Coupon] ([Code],[DiscountPercent],[Scope],[StartDateUtc],[EndDateUtc],[UsageLimit],[UsedCount],[IsActive]) " +
                "VALUES ('LEGACY10',10,0,{0},{1},10,3,1)", now.AddDays(-30), now.AddDays(30));

            await seed.Database.ExecuteSqlRawAsync(
                "INSERT INTO [Enrollment] ([StudentId],[CourseId],[Status],[PricePaid],[EnrolledAtUtc],[CompletedAtUtc]) " +
                "VALUES ({0},{1},1,10,{2},{2})", a.StudentId, b.CourseId, now.AddDays(-5));
        }

        Snapshot before;
        await using (var pre = scratch.CreateContext()) before = await SnapshotAsync(pre);

        scratch.MigrateTo();

        await using var db = scratch.CreateContext();
        var after = await SnapshotAsync(db);

        // Unchanged row counts and historical financial totals.
        Assert.Equal(before, after);
        Assert.Equal(4, after.Orders);
        Assert.Equal(4, after.Items);

        // Pending duplicate expiry: student A's older Pending (10 at -2h) is expired, the newer one (12 at -1h) stays.
        Assert.Equal(1, await ScalarAsync<int>(db,
            "SELECT COUNT(*) AS [Value] FROM [Order] WHERE [Status] = 0 AND [Total] = 12"));
        Assert.Equal(1, await ScalarAsync<int>(db,
            "SELECT COUNT(*) AS [Value] FROM [Order] WHERE [Status] = 2 AND [Total] = 10"));
        Assert.Equal(1, await ScalarAsync<int>(db,
            "SELECT COUNT(*) AS [Value] FROM [Order] WHERE [Status] = 0 AND [Total] = 9"));
    }

    [Fact]
    public async Task Backfill_Sets_Legacy_Commission_Currency_And_Pending_Expiry()
    {
        using var scratch = new ScratchDatabase();
        scratch.MigrateTo(PreStripeMigration);

        int studentA, studentB;
        await using (var seed = scratch.CreateContext())
        {
            var a = await SeedLegacyGraphAsync(seed);
            var b = await SeedLegacyGraphAsync(seed);
            studentA = a.StudentId;
            studentB = b.StudentId;
            var now = DateTime.UtcNow;

            await InsertLegacyOrderAsync(seed, a.StudentId, a.CourseId, status: 0, price: 10m, couponCode: null, createdUtc: now.AddHours(-2));
            await InsertLegacyOrderAsync(seed, a.StudentId, a.CourseId, status: 0, price: 12m, couponCode: null, createdUtc: now.AddHours(-1));
            await InsertLegacyOrderAsync(seed, b.StudentId, b.CourseId, status: 0, price: 9m, couponCode: null, createdUtc: now.AddHours(-1));
            await InsertLegacyOrderAsync(seed, b.StudentId, b.CourseId, status: 1, price: 30m, couponCode: null, createdUtc: now.AddHours(-3));
        }

        scratch.MigrateTo();

        await using var db = scratch.CreateContext();

        // Legacy rows: commission 0, whole amount to the instructor, USD default, no platform fee.
        Assert.Equal(0, await ScalarAsync<int>(db, "SELECT COUNT(*) AS [Value] FROM [OrderItem] WHERE [CommissionPercent] <> 0 OR [PlatformFee] <> 0"));
        Assert.Equal(0, await ScalarAsync<int>(db, "SELECT COUNT(*) AS [Value] FROM [OrderItem] WHERE [InstructorEarning] <> [PricePaid]"));
        Assert.Equal(0, await ScalarAsync<int>(db, "SELECT COUNT(*) AS [Value] FROM [Order] WHERE [Currency] <> 'USD'"));
        Assert.Equal(0, await ScalarAsync<int>(db, "SELECT COUNT(*) AS [Value] FROM [Order] WHERE [CommissionPercent] <> 0"));

        // Instructor backfilled from the course, which is the only possible source for legacy items.
        Assert.Equal(0, await ScalarAsync<int>(db,
            "SELECT COUNT(*) AS [Value] FROM [OrderItem] oi INNER JOIN [Course] c ON c.[CourseId] = oi.[CourseId] WHERE oi.[InstructorProfileId] <> c.[InstructorProfileId]"));

        // Duplicate Pending expiry is per student: only the newest open checkout survives.
        Assert.Equal(1, await ScalarAsync<int>(db,
            "SELECT COUNT(*) AS [Value] FROM [Order] WHERE [StudentId] = {0} AND [Status] = 2", studentA));
        Assert.Equal(1, await ScalarAsync<int>(db,
            "SELECT COUNT(*) AS [Value] FROM [Order] WHERE [StudentId] = {0} AND [Status] = 0", studentA));
        Assert.Equal(1, await ScalarAsync<int>(db,
            "SELECT COUNT(*) AS [Value] FROM [Order] WHERE [StudentId] = {0} AND [Status] = 0", studentB));
        Assert.Equal(0, await ScalarAsync<int>(db,
            "SELECT COUNT(*) AS [Value] FROM [Order] WHERE [StudentId] = {0} AND [Status] = 2", studentB));
        Assert.Equal(1, await ScalarAsync<int>(db,
            "SELECT COUNT(*) AS [Value] FROM [Order] WHERE [StudentId] = {0} AND [Status] = 1", studentB));
    }

    [Fact]
    public async Task Legacy_Enrollments_And_Coupons_Keep_Their_Values()
    {
        using var scratch = new ScratchDatabase();
        scratch.MigrateTo(PreStripeMigration);

        await using (var seed = scratch.CreateContext())
        {
            var a = await SeedLegacyGraphAsync(seed);
            await seed.Database.ExecuteSqlRawAsync(
                "INSERT INTO [Enrollment] ([StudentId],[CourseId],[Status],[PricePaid],[EnrolledAtUtc],[CompletedAtUtc]) " +
                "VALUES ({0},{1},1,10,{2},{2})", a.StudentId, a.CourseId, DateTime.UtcNow.AddDays(-5));
            await seed.Database.ExecuteSqlRawAsync(
                "INSERT INTO [Coupon] ([Code],[DiscountPercent],[Scope],[StartDateUtc],[EndDateUtc],[UsageLimit],[UsedCount],[IsActive]) " +
                "VALUES ('LEGACYKEEP',10,0,{0},{1},10,3,1)", DateTime.UtcNow.AddDays(-30), DateTime.UtcNow.AddDays(30));
        }

        scratch.MigrateTo();

        await using var db = scratch.CreateContext();
        Assert.Equal(1, await ScalarAsync<int>(db, "SELECT COUNT(*) AS [Value] FROM [Enrollment] WHERE [Status] = 1 AND [PricePaid] = 10 AND [OrderId] IS NULL AND [RevokedAtUtc] IS NULL"));
        Assert.Equal(3, await ScalarAsync<int>(db, "SELECT [UsedCount] AS [Value] FROM [Coupon] WHERE [Code] = 'LEGACYKEEP'"));
        Assert.Equal(0, await ScalarAsync<int>(db, "SELECT [ReservedCount] AS [Value] FROM [Coupon] WHERE [Code] = 'LEGACYKEEP'"));
    }

    [Fact]
    public async Task Backfill_Throw_Guard_Is_Unreachable_Because_Course_Instructor_Is_Not_Nullable()
    {
        using var scratch = new ScratchDatabase();
        scratch.MigrateTo();

        await using var db = scratch.CreateContext();
        // The THROW in the backfill fires only when an OrderItem still lacks an instructor after the join.
        // The join source is Course.InstructorProfileId, which is NOT NULL, so the guard is defence-in-depth.
        Assert.Equal(1, await ScalarAsync<int>(db,
            "SELECT COUNT(*) AS [Value] FROM sys.columns WHERE [object_id] = OBJECT_ID('dbo.Course') AND [name] = 'InstructorProfileId' AND [is_nullable] = 0"));
    }

    // Seed against the historical AddCommerce schema.
    private static async Task<GraphIds> SeedLegacyGraphAsync(ApplicationDbContext db)
    {
        var tag = CommerceFixtures.Tag();
        var now = DateTime.UtcNow;

        var instructor = new ApplicationUser
        {
            UserName = $"i{tag}@eduhub.test",
            Email = $"i{tag}@eduhub.test",
            DisplayName = "Instructor",
            CreatedAtUtc = now
        };

        var student = new ApplicationUser
        {
            UserName = $"s{tag}@eduhub.test",
            Email = $"s{tag}@eduhub.test",
            DisplayName = "Student",
            CreatedAtUtc = now
        };

        db.ApplicationUsers.AddRange(instructor, student);
        await db.SaveChangesAsync();

        // Seed only columns available in AddCommerce. The current EF model includes
        // profile metadata introduced by later migrations and cannot insert this row.
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO [InstructorProfiles] ([InstructorProfileId],[ApprovalStatus],[AppliedAtUtc]) " +
            "VALUES ({0},{1},{2})",
            instructor.Id, (int)InstructorApprovalStatus.Approved, now);

        db.StudentProfiles.Add(new StudentProfile
        {
            StudentId = student.Id
        });

        var category = new Category
        {
            Name = $"Cat {tag}",
            Slug = $"cat-{tag}"
        };

        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var code = $"C{tag}";

        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO [Course] " +
            "([InstructorProfileId],[CategoryId],[Code],[Slug]," +
            "[Title],[Description],[Price],[Level],[Status]," +
            "[CreatedAtUtc],[UpdatedAtUtc]) " +
            "VALUES ({0},{1},{2},{3},{4},{5},{6},0,0,{7},{7})",
            instructor.Id, category.CategoryId, code,
            $"course-{tag}", $"Course {tag}",
            "Test description", 10m, now);

        var courseId = await ScalarAsync<int>(db,
            "SELECT [CourseId] AS [Value] FROM [Course] WHERE [Code] = {0}",
            code);

        return new GraphIds(
            student.Id, instructor.Id,
            courseId, category.CategoryId);
    }

    // ---- helpers ----

    private static Task<T> ScalarAsync<T>(ApplicationDbContext db, string sql, params object[] args) =>
        db.Database.SqlQueryRaw<T>(sql, args).SingleAsync();

    private static async Task<Snapshot> SnapshotAsync(ApplicationDbContext db) => new(
        await ScalarAsync<int>(db, "SELECT COUNT(*) AS [Value] FROM [Order]"),
        await ScalarAsync<int>(db, "SELECT COUNT(*) AS [Value] FROM [OrderItem]"),
        await ScalarAsync<int>(db, "SELECT COUNT(*) AS [Value] FROM [Enrollment]"),
        await ScalarAsync<int>(db, "SELECT COUNT(*) AS [Value] FROM [Coupon]"),
        await ScalarAsync<decimal>(db, "SELECT SUM([Total]) AS [Value] FROM [Order]"),
        await ScalarAsync<decimal>(db, "SELECT SUM([PricePaid]) AS [Value] FROM [OrderItem]"),
        await ScalarAsync<decimal>(db, "SELECT SUM([PricePaid]) AS [Value] FROM [Enrollment]"),
        await ScalarAsync<int>(db, "SELECT SUM([UsedCount]) AS [Value] FROM [Coupon]"));

    /// <summary>Inserts one legacy order and its single item using only pre-Stripe columns.</summary>
    private static async Task<int> InsertLegacyOrderAsync(
        ApplicationDbContext db, int studentId, int courseId, byte status, decimal price, string? couponCode, DateTime createdUtc)
    {
        // Every parameter is non-null: EF's raw-SQL path cannot map null/DBNull, so NULLs are produced in SQL.
        var receipt = CommerceFixtures.Tag() + CommerceFixtures.Tag();
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO [Order] ([ReceiptNumber],[StudentId],[Status],[ListTotal],[DiscountTotal],[Total],[CouponCode],[CreatedAtUtc],[PaidAtUtc]) " +
            "VALUES ({0},{1},{2},{3},0,{3},NULLIF({4},''),{5},CASE WHEN {2} = 1 THEN {5} END)",
            receipt, studentId, status, price, couponCode ?? string.Empty, createdUtc);

        var orderId = await ScalarAsync<int>(db, "SELECT [OrderId] AS [Value] FROM [Order] WHERE [ReceiptNumber] = {0}", receipt);
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO [OrderItem] ([OrderId],[LineNumber],[CourseId],[CourseTitle],[ListPrice],[DiscountApplied],[PricePaid]) " +
            "VALUES ({0},1,{1},'Legacy course',{2},0,{2})", orderId, courseId, price);
        return orderId;
    }
}
