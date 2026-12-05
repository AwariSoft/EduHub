using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Commerce;
using EduHub.Tests.Integration.Auth;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Commerce;

/// <summary>
/// The supported application contract for soft-deleted courses (BR-22 with historical-record exceptions):
/// historical receipts keep the course, while catalog, cart and purchase flows exclude it.
/// Unlike <see cref="SoftDeleteHistoryTests"/>, these tests exercise the real services through DI.
/// </summary>
public class SoftDeletedCourseContractTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
{
    private const string Unavailable = "This course is no longer available.";

    /// <summary>Seeds a published course with a paid order and a section.</summary>
    private static async Task<(GraphIds G, int OrderId)> SeedPublishedWithPaidOrderAsync(ApplicationDbContext db)
    {
        var g = await CommerceFixtures.SeedGraphAsync(db);
        var course = await db.Courses.SingleAsync(c => c.CourseId == g.CourseId);
        course.Status = CourseStatus.Published;
        await db.SaveChangesAsync();

        var order = await CommerceFixtures.AddOrderAsync(db, g, OrderStatus.Paid);
        db.Sections.Add(new Section { CourseId = g.CourseId, Title = "Intro", OrderIndex = 0 });
        await db.SaveChangesAsync();
        return (g, order.OrderId);
    }

    private static async Task SoftDeleteAsync(ApplicationDbContext db, int courseId)
    {
        var course = await db.Courses.IgnoreQueryFilters().SingleAsync(c => c.CourseId == courseId);
        course.IsDeleted = true;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Owner_Receipt_Keeps_Removed_Course_Line()
    {
        GraphIds g = null!;
        int orderId = 0;
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            (g, orderId) = await SeedPublishedWithPaidOrderAsync(db);
            await SoftDeleteAsync(db, g.CourseId);
        });

        await factory.RunAsync(async sp =>
        {
            var receipt = await sp.GetRequiredService<IOrderService>().GetOwnedReceiptAsync(g.StudentId, orderId);

            Assert.NotNull(receipt);
            var line = Assert.Single(receipt!.Lines);
            Assert.Equal(g.CourseId, line.CourseId);
            Assert.True(line.CourseRemoved);
            Assert.Equal(OrderStatus.Paid, receipt.Status);
        });
    }

    [Fact]
    public async Task Receipt_Is_Hidden_From_Other_Users_And_Missing_Orders()
    {
        GraphIds g = null!;
        int orderId = 0;
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            (g, orderId) = await SeedPublishedWithPaidOrderAsync(db);
            await SoftDeleteAsync(db, g.CourseId);
        });

        await factory.RunAsync(async sp =>
        {
            var orders = sp.GetRequiredService<IOrderService>();

            // Another user's id must not reveal the order, even though the course is removed.
            Assert.Null(await orders.GetOwnedReceiptAsync(g.InstructorId, orderId));
            Assert.Null(await orders.GetOwnedReceiptAsync(g.StudentId, orderId + 9999));
        });
    }

    [Fact]
    public async Task Catalog_Excludes_Removed_Course_While_Section_Filter_Still_Applies()
    {
        GraphIds g = null!;
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            (g, _) = await SeedPublishedWithPaidOrderAsync(db);
            await SoftDeleteAsync(db, g.CourseId);
        });

        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.Courses.AnyAsync(c => c.CourseId == g.CourseId));

            // Only the Course filter is bypassed here; the unnamed Section filter must still hide the section.
            var sections = await db.Sections.IgnoreQueryFilters([CourseQueryFilters.SoftDelete])
                .CountAsync(s => s.CourseId == g.CourseId);
            Assert.Equal(0, sections);
        });
    }

    [Fact]
    public async Task Cart_Shows_Removed_Course_As_Unavailable_And_Checkout_Rejects_It()
    {
        GraphIds g = null!;
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            g = await CommerceFixtures.SeedGraphAsync(db);
            var course = await db.Courses.SingleAsync(c => c.CourseId == g.CourseId);
            course.Status = CourseStatus.Published;
            course.Price = 25m;
            await db.SaveChangesAsync();

            await sp.GetRequiredService<ICartService>().AddCourseAsync(g.StudentId, g.CourseId);
            await SoftDeleteAsync(db, g.CourseId);
        });

        await factory.RunAsync(async sp =>
        {
            var cart = sp.GetRequiredService<ICartService>();
            var quote = await cart.GetQuoteAsync(g.StudentId);
            var line = Assert.Single(quote.Lines);
            Assert.False(line.IsAvailable);
            Assert.Equal(Unavailable, line.UnavailableReason);

            var checkout = await sp.GetRequiredService<IOrderService>().CreateOrderAsync(g.StudentId);
            Assert.Null(checkout.OrderId);
            Assert.NotNull(checkout.Error);

            // The line stays in the cart so the student can remove it.
            Assert.Single((await cart.GetQuoteAsync(g.StudentId)).Lines);
        });
    }

    [Fact]
    public async Task AddToCart_Throws_NotFound_For_Removed_Course()
    {
        GraphIds g = null!;
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            g = await CommerceFixtures.SeedGraphAsync(db);
            var course = await db.Courses.SingleAsync(c => c.CourseId == g.CourseId);
            course.Status = CourseStatus.Published;
            await db.SaveChangesAsync();
            await SoftDeleteAsync(db, g.CourseId);
        });

        await factory.RunAsync(async sp =>
        {
            var cart = sp.GetRequiredService<ICartService>();
            await Assert.ThrowsAsync<NotFoundException>(() => cart.AddCourseAsync(g.StudentId, g.CourseId));
        });
    }
}
