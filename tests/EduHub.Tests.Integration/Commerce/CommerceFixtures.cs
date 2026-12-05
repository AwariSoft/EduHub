using EduHub.Data;
using EduHub.Data.Entities;

namespace EduHub.Tests.Integration.Commerce;

public sealed record GraphIds(int StudentId, int InstructorId, int CourseId, int CategoryId);

/// <summary>Builds valid rows through EF so that tests can then break one rule at a time with raw SQL.</summary>
internal static class CommerceFixtures
{
    /// <summary>Short unique suffix so that rows from different tests never collide.</summary>
    public static string Tag() => Guid.NewGuid().ToString("N")[..8];

    public static async Task<GraphIds> SeedGraphAsync(ApplicationDbContext db)
    {
        var tag = Tag();
        var instructor = new ApplicationUser { UserName = $"i{tag}@eduhub.test", Email = $"i{tag}@eduhub.test", DisplayName = "Instructor", CreatedAtUtc = DateTime.UtcNow };
        var student = new ApplicationUser { UserName = $"s{tag}@eduhub.test", Email = $"s{tag}@eduhub.test", DisplayName = "Student", CreatedAtUtc = DateTime.UtcNow };
        db.ApplicationUsers.AddRange(instructor, student);
        await db.SaveChangesAsync();

        db.InstructorProfiles.Add(new InstructorProfile { InstructorProfileId = instructor.Id, ApprovalStatus = InstructorApprovalStatus.Approved, AppliedAtUtc = DateTime.UtcNow });
        db.StudentProfiles.Add(new StudentProfile { StudentId = student.Id });
        var category = new Category { Name = $"Cat {tag}", Slug = $"cat-{tag}" };
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var course = new Course
        {
            InstructorProfileId = instructor.Id,
            CategoryId = category.CategoryId,
            Code = $"C{tag}",
            Slug = $"course-{tag}",
            Title = $"Course {tag}",
            Description = "Test description",
            Price = 10m,
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow,
        };
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        return new GraphIds(student.Id, instructor.Id, course.CourseId, category.CategoryId);
    }

    public static async Task<Order> AddOrderAsync(ApplicationDbContext db, GraphIds g, OrderStatus status, string? stripeSessionId = null)
    {
        var order = new Order
        {
            ReceiptNumber = Tag() + Tag(),
            StudentId = g.StudentId,
            Status = status,
            ListTotal = 10m,
            DiscountTotal = 0m,
            Total = 10m,
            Currency = "USD",
            CommissionPercent = 20m,
            StripeSessionId = stripeSessionId,
            CreatedAtUtc = DateTime.UtcNow,
            Items =
            [
                new OrderItem
                {
                    LineNumber = 1,
                    CourseId = g.CourseId,
                    CourseTitle = "Course snapshot",
                    ListPrice = 10m,
                    DiscountApplied = 0m,
                    PricePaid = 10m,
                    InstructorProfileId = g.InstructorId,
                    CommissionPercent = 20m,
                    PlatformFee = 2m,
                    InstructorEarning = 8m,
                },
            ],
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    public static async Task<Coupon> AddCouponAsync(ApplicationDbContext db, int usageLimit = 2, decimal discountPercent = 10m)
    {
        var now = DateTime.UtcNow;
        var coupon = new Coupon
        {
            Code = "CP" + Tag().ToUpperInvariant(),
            DiscountPercent = discountPercent,
            Scope = CouponScope.SiteWide,
            StartDateUtc = now.AddDays(-1),
            EndDateUtc = now.AddDays(10),
            UsageLimit = usageLimit,
            UsedCount = 0,
            ReservedCount = 0,
            IsActive = true,
        };
        db.Coupons.Add(coupon);
        await db.SaveChangesAsync();
        return coupon;
    }
}
