using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Services.Catalog;
using EduHub.Tests.Integration.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace EduHub.Tests.Integration.Catalog;

public sealed class PublicCatalogRecoveryTests(EduHubWebFactory factory) : IClassFixture<EduHubWebFactory>
{
    [Fact]
    public async Task Public_catalog_filters_and_details_exclude_hidden_courses_and_protected_content()
    {
        var approved = await factory.CreateUserAsync("r05-approved@eduhub.test", RoleNames.Instructor, true);
        var inactive = await factory.CreateUserAsync("r05-inactive@eduhub.test", RoleNames.Instructor, true);
        var pending = await factory.CreateUserAsync("r05-pending@eduhub.test", RoleNames.Instructor, true);
        var student = await factory.CreateUserAsync("r05-student@eduhub.test", RoleNames.Student, true);
        await factory.SetActiveAsync("r05-inactive@eduhub.test", false);
        var ids = await factory.QueryAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var now = DateTime.UtcNow;
            db.InstructorProfiles.AddRange(
                new InstructorProfile { InstructorProfileId = approved, ApprovalStatus = InstructorApprovalStatus.Approved, AppliedAtUtc = now },
                new InstructorProfile { InstructorProfileId = inactive, ApprovalStatus = InstructorApprovalStatus.Approved, AppliedAtUtc = now },
                new InstructorProfile { InstructorProfileId = pending, ApprovalStatus = InstructorApprovalStatus.Pending, AppliedAtUtc = now });
            var cat = new Category { Name = "R05 catalog fixture", Slug = "r05-catalog-fixture" };
            db.Categories.Add(cat);
            await db.SaveChangesAsync();
            Course Make(string suffix, int owner, CourseStatus status, decimal price, bool deleted = false) => new()
            {
                InstructorProfileId = owner, CategoryId = cat.CategoryId, Code = "R05-" + suffix,
                Slug = "r05-" + suffix, Title = "R05 " + suffix, Description = "R05 fixture search",
                Price = price, Status = status, Level = CourseLevel.Beginner, IsDeleted = deleted,
                CreatedAtUtc = now, UpdatedAtUtc = now, PublishedAtUtc = status == CourseStatus.Published ? now : null
            };
            var free = Make("free", approved, CourseStatus.Published, 0m);
            var paid = Make("paid", approved, CourseStatus.Published, 30m);
            var draft = Make("draft", approved, CourseStatus.Draft, 20m);
            var removed = Make("removed", approved, CourseStatus.Published, 20m, true);
            var disabled = Make("disabled", inactive, CourseStatus.Published, 20m);
            var awaiting = Make("pending", pending, CourseStatus.Published, 20m);
            paid.Sections.Add(new Section { Title = "Second section", OrderIndex = 2 });
            paid.Sections.Add(new Section { Title = "First section", OrderIndex = 1, Lessons = new List<Lesson> {
                new() { Title = "Second lesson", OrderIndex = 2, DurationSeconds = 60, VideoUrl = "https://example.test/private-video" },
                new() { Title = "First lesson", OrderIndex = 1, DurationSeconds = 120, IsFreePreview = true, Description = "private-lesson-description" }
            } });
            db.Courses.AddRange(free, paid, draft, removed, disabled, awaiting);
            await db.SaveChangesAsync();
            db.Enrollments.Add(new Enrollment { StudentId = student, CourseId = free.CourseId, Status = EnrollmentStatus.Active, EnrolledAtUtc = now });
            await db.SaveChangesAsync();
            return (Free: free.CourseId, Paid: paid.CourseId, Hidden: new[] { draft.CourseId, removed.CourseId, disabled.CourseId, awaiting.CourseId }, Category: cat.CategoryId);
        });
        var list = await factory.QueryAsync(sp => sp.GetRequiredService<IPublicCatalogService>().BrowseAsync(new(Q: "R05 fixture search", Sort: "price-asc")));
        Assert.Equal(new[] { ids.Free, ids.Paid }, list.Courses.Select(c => c.Id).ToArray());
        var freeList = await factory.QueryAsync(sp => sp.GetRequiredService<IPublicCatalogService>().BrowseAsync(new(CategoryId: ids.Category, InstructorId: approved, Level: CourseLevel.Beginner, Price: "free", Page: 999)));
        Assert.Equal(ids.Free, Assert.Single(freeList.Courses).Id);
        Assert.Equal(1, freeList.Filter.Page);
        var detail = await factory.QueryAsync(sp => sp.GetRequiredService<IPublicCatalogService>().GetAsync(ids.Paid, student));
        Assert.NotNull(detail);
        Assert.False(detail.HasAccess);
        Assert.Equal("First section", detail.Sections[0].Title);
        Assert.Equal("First lesson", detail.Sections[0].Lessons[0].Title);
        Assert.Equal(180, detail.Course.DurationSeconds);
        var enrolled = await factory.QueryAsync(sp => sp.GetRequiredService<IPublicCatalogService>().GetAsync(ids.Free, student));
        Assert.True(enrolled!.HasAccess);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        var html = await client.GetStringAsync($"/courses/{ids.Paid}");
        Assert.Contains("R05 paid", html);
        Assert.Contains("First lesson", html);
        Assert.DoesNotContain("private-video", html);
        Assert.DoesNotContain("private-lesson-description", html);
        foreach (var id in ids.Hidden)
        {
            Assert.Null(await factory.QueryAsync(sp => sp.GetRequiredService<IPublicCatalogService>().GetAsync(id, null)));
            using var response = await client.GetAsync($"/courses/{id}");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        var searchHtml = await client.GetStringAsync("/courses?q=R05%20fixture%20search&price=free");
        Assert.Contains("R05 free", searchHtml);
        Assert.DoesNotContain("R05 paid", searchHtml);
    }

    [Fact]
    public async Task Empty_catalog_is_public_and_does_not_invent_courses()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var html = await client.GetStringAsync("/courses?q=r05-impossible-search-42354");
        Assert.Contains("No courses match these filters.", html);
        Assert.Contains("0 courses found", html);
        Assert.DoesNotContain("UI/UX Design: From zero to portfolio", html);
    }
}
