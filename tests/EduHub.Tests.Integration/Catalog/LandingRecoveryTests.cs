using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Services.Catalog;
using EduHub.Tests.Integration.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Catalog;

/// <summary>R03: real SQL Server visibility and preview separation. Uses only the factory's isolated database.</summary>
public sealed class LandingRecoveryTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
{
    [Fact]
    public async Task Public_Discovery_Excludes_Drafts_SoftDeleted_And_Ineligible_Instructors()
    {
        var approved = await factory.CreateUserAsync("r03-approved@eduhub.test", RoleNames.Instructor, true);
        var inactive = await factory.CreateUserAsync("r03-inactive@eduhub.test", RoleNames.Instructor, true);
        var pending = await factory.CreateUserAsync("r03-pending@eduhub.test", RoleNames.Instructor, true);
        await factory.SetActiveAsync("r03-inactive@eduhub.test", false);
        await factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var now = DateTime.UtcNow;
            db.InstructorProfiles.AddRange(
                new InstructorProfile { InstructorProfileId = approved, ApprovalStatus = InstructorApprovalStatus.Approved, AppliedAtUtc = now },
                new InstructorProfile { InstructorProfileId = inactive, ApprovalStatus = InstructorApprovalStatus.Approved, AppliedAtUtc = now },
                new InstructorProfile { InstructorProfileId = pending, ApprovalStatus = InstructorApprovalStatus.Pending, AppliedAtUtc = now });
            var category = new Category { Name = "R03 discovery test", Slug = "r03-discovery-test" };
            db.Categories.Add(category);
            await db.SaveChangesAsync();
            Course Make(int owner, string name, CourseStatus status, bool deleted = false) => new()
            {
                InstructorProfileId = owner, CategoryId = category.CategoryId, Code = "R03-" + name,
                Slug = "r03-" + name, Title = "R03 " + name, Description = "R03 search fixture", Price = 25m,
                Status = status, IsDeleted = deleted, CreatedAtUtc = now, UpdatedAtUtc = now,
                ThumbnailPath = name == "visible" ? "thumb-0123456789abcdef0123456789abcdef.png" : null,
                PublishedAtUtc = status == CourseStatus.Published ? now : null
            };
            db.Courses.AddRange(Make(approved, "visible", CourseStatus.Published),
                Make(approved, "draft", CourseStatus.Draft), Make(approved, "deleted", CourseStatus.Published, true),
                Make(inactive, "inactive", CourseStatus.Published), Make(pending, "pending", CourseStatus.Published));
            await db.SaveChangesAsync();
        });
        var result = await factory.QueryAsync(sp => sp.GetRequiredService<ILandingCatalogService>()
            .GetAsync("R03 search fixture", null, false, 1));
        var course = Assert.Single(result.Courses);
        Assert.Equal("R03 visible", course.Title);
        Assert.Equal(25m, course.Price);
        Assert.True(course.HasThumbnail);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        var html = await client.GetStringAsync("/?q=R03%20search%20fixture");
        Assert.Contains($"/course-thumbnails/{course.Id}", html);
        Assert.Contains("eh-live-course-photo", html);
        Assert.Equal(1, result.Matches);
        var free = await factory.QueryAsync(sp => sp.GetRequiredService<ILandingCatalogService>()
            .GetAsync("R03 search fixture", null, true, 1));
        Assert.Empty(free.Courses);
    }

    [Fact]
    public async Task Anonymous_Homepage_Uses_Real_Data_And_Development_Preview_Is_Explicit()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        var live = await client.GetStringAsync("/?q=R03-no-such-course");
        Assert.Contains("Big ambitions.", live);
        Assert.Contains("No courses match these filters.", live);
        Assert.DoesNotContain("UI/UX Design: From zero to portfolio", live);
        var preview = await client.GetAsync("/?designPreview=true");
        preview.EnsureSuccessStatusCode();
        var html = await preview.Content.ReadAsStringAsync();
        Assert.Contains("UI/UX Design: From zero to portfolio", html);
        Assert.Contains("these cards cannot be purchased", html);
        Assert.True(preview.Headers.CacheControl?.NoStore == true);
    }
}
