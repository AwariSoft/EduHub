using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Tests.Integration.Auth;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Tests.Integration.Catalog;

/// <summary>W1-06: database-level rules for the catalog schema, run against a throwaway SQL Server database.</summary>
public class CatalogPersistenceTests : IClassFixture<EduHubWebFactory>
{
    private readonly EduHubWebFactory _factory;

    public CatalogPersistenceTests(EduHubWebFactory factory) => _factory = factory;

    [Fact]
    public async Task Course_Persists_With_Category_Instructor_And_Defaults()
    {
        var instructorId = await _factory.CreateUserAsync("catalog-instructor-1@eduhub.test", RoleNames.Instructor, confirmed: true);
        await using var db = CreateDb();
        var categoryId = await SeedCategoryAsync(db, "Persist Cat", "persist-cat-1");
        await SeedInstructorProfileAsync(db, instructorId);

        var course = NewCourse(instructorId, categoryId, "C-PERSIST-1", "persist-course-1");
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        await using var verify = CreateDb();
        var saved = await verify.Courses.AsNoTracking().SingleAsync(c => c.Code == "C-PERSIST-1");
        Assert.Equal(CourseStatus.Draft, saved.Status);
        Assert.Equal(CourseLevel.Beginner, saved.Level);
        Assert.Equal(0m, saved.AverageRating);
        Assert.Equal(0, saved.ReviewCount);
        Assert.False(saved.IsDeleted);
        Assert.NotEmpty(saved.RowVersion);
    }

    [Fact]
    public async Task Duplicate_Course_Code_Is_Rejected_By_Database()
    {
        var instructorId = await _factory.CreateUserAsync("catalog-instructor-2@eduhub.test", RoleNames.Instructor, confirmed: true);
        await using var db = CreateDb();
        var categoryId = await SeedCategoryAsync(db, "Dup Cat", "dup-cat-1");
        await SeedInstructorProfileAsync(db, instructorId);
        db.Courses.Add(NewCourse(instructorId, categoryId, "C-DUP-1", "dup-course-a"));
        await db.SaveChangesAsync();

        await using var second = CreateDb();
        second.Courses.Add(NewCourse(instructorId, categoryId, "C-DUP-1", "dup-course-b"));
        await AssertSqlUniqueViolationAsync(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task Duplicate_Course_Slug_Is_Rejected_By_Database()
    {
        var instructorId = await _factory.CreateUserAsync("catalog-instructor-3@eduhub.test", RoleNames.Instructor, confirmed: true);
        await using var db = CreateDb();
        var categoryId = await SeedCategoryAsync(db, "Slug Cat", "slug-cat-1");
        await SeedInstructorProfileAsync(db, instructorId);
        db.Courses.Add(NewCourse(instructorId, categoryId, "C-SLUG-1", "shared-slug"));
        await db.SaveChangesAsync();

        await using var second = CreateDb();
        second.Courses.Add(NewCourse(instructorId, categoryId, "C-SLUG-2", "shared-slug"));
        await AssertSqlUniqueViolationAsync(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task Negative_Price_Is_Rejected_By_Check_Constraint()
    {
        var instructorId = await _factory.CreateUserAsync("catalog-instructor-4@eduhub.test", RoleNames.Instructor, confirmed: true);
        await using var db = CreateDb();
        var categoryId = await SeedCategoryAsync(db, "Price Cat", "price-cat-1");
        await SeedInstructorProfileAsync(db, instructorId);
        var course = NewCourse(instructorId, categoryId, "C-PRICE-1", "price-course-1");
        course.Price = -1m;
        db.Courses.Add(course);

        await AssertSqlCheckViolationAsync(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Course_Status_Outside_Allowed_Values_Is_Rejected_By_Check_Constraint()
    {
        var instructorId = await _factory.CreateUserAsync("catalog-instructor-5@eduhub.test", RoleNames.Instructor, confirmed: true);
        await using var db = CreateDb();
        var categoryId = await SeedCategoryAsync(db, "Status Cat", "status-cat-1");
        await SeedInstructorProfileAsync(db, instructorId);
        var course = NewCourse(instructorId, categoryId, "C-STATUS-1", "status-course-1");
        course.Status = (CourseStatus)9;
        db.Courses.Add(course);

        await AssertSqlCheckViolationAsync(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Deleting_A_Course_Cascades_Only_To_Its_Tags()
    {
        var instructorId = await _factory.CreateUserAsync("catalog-instructor-6@eduhub.test", RoleNames.Instructor, confirmed: true);
        await using var db = CreateDb();
        var categoryId = await SeedCategoryAsync(db, "Cascade Cat", "cascade-cat-1");
        await SeedInstructorProfileAsync(db, instructorId);
        var tag = new Tag { Name = "cascade-tag-1" };
        var course = NewCourse(instructorId, categoryId, "C-CASC-1", "cascade-course-1");
        course.CourseTags.Add(new CourseTag { Course = course, Tag = tag });
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        var courseId = course.CourseId;

        // Raw SQL bypasses the soft-delete filter, which is exactly what this test needs to exercise.
        await using var hard = CreateDb();
        await hard.Database.ExecuteSqlRawAsync("DELETE FROM [Course] WHERE [CourseId] = {0}", courseId);

        await using var verify = CreateDb();
        Assert.Equal(0, await verify.CourseTags.IgnoreQueryFilters().CountAsync(ct => ct.CourseId == courseId));
        Assert.Equal(1, await verify.Tags.CountAsync(t => t.Name == "cascade-tag-1"));
    }

    [Fact]
    public async Task Course_With_Sections_Cannot_Be_Hard_Deleted()
    {
        var instructorId = await _factory.CreateUserAsync("catalog-instructor-7@eduhub.test", RoleNames.Instructor, confirmed: true);
        await using var db = CreateDb();
        var categoryId = await SeedCategoryAsync(db, "NoAction Cat", "noaction-cat-1");
        await SeedInstructorProfileAsync(db, instructorId);
        var course = NewCourse(instructorId, categoryId, "C-NOACT-1", "noaction-course-1");
        course.Sections.Add(new Section { Title = "S1", OrderIndex = 1 });
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        var courseId = course.CourseId;

        await using var hard = CreateDb();
        await Assert.ThrowsAsync<SqlException>(() =>
            hard.Database.ExecuteSqlRawAsync("DELETE FROM [Course] WHERE [CourseId] = {0}", courseId));
    }

    [Fact]
    public async Task Soft_Deleted_Course_Is_Hidden_From_Default_Queries_But_Retained()
    {
        var instructorId = await _factory.CreateUserAsync("catalog-instructor-8@eduhub.test", RoleNames.Instructor, confirmed: true);
        await using var db = CreateDb();
        var categoryId = await SeedCategoryAsync(db, "Soft Cat", "soft-cat-1");
        await SeedInstructorProfileAsync(db, instructorId);
        var course = NewCourse(instructorId, categoryId, "C-SOFT-1", "soft-course-1");
        course.Sections.Add(new Section { Title = "S1", OrderIndex = 1 });
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        var courseId = course.CourseId;

        await using var softDelete = CreateDb();
        var tracked = await softDelete.Courses.IgnoreQueryFilters().SingleAsync(c => c.CourseId == courseId);
        tracked.IsDeleted = true;
        await softDelete.SaveChangesAsync();

        await using var verify = CreateDb();
        Assert.False(await verify.Courses.AnyAsync(c => c.CourseId == courseId));
        Assert.False(await verify.Sections.AnyAsync(s => s.CourseId == courseId));
        Assert.True(await verify.Courses.IgnoreQueryFilters().AnyAsync(c => c.CourseId == courseId && c.IsDeleted));
        Assert.True(await verify.Sections.IgnoreQueryFilters().AnyAsync(s => s.CourseId == courseId));
    }

    private ApplicationDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(_factory.ConnectionString).Options;
        return new ApplicationDbContext(options);
    }

    private static Course NewCourse(int instructorId, int categoryId, string code, string slug) => new()
    {
        InstructorProfileId = instructorId,
        CategoryId = categoryId,
        Code = code,
        Slug = slug,
        Title = $"Course {code}",
        Description = "Test description",
        Price = 10m,
        CreatedAtUtc = DateTime.UtcNow,
        UpdatedAtUtc = DateTime.UtcNow,
    };

    private static async Task<int> SeedCategoryAsync(ApplicationDbContext db, string name, string slug)
    {
        var category = new Category { Name = name, Slug = slug };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return category.CategoryId;
    }

    private static async Task SeedInstructorProfileAsync(ApplicationDbContext db, int userId)
    {
        db.InstructorProfiles.Add(new InstructorProfile
        {
            InstructorProfileId = userId,
            ApprovalStatus = InstructorApprovalStatus.Approved,
            AppliedAtUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    // 2601 / 2627 = unique index or constraint violation; 547 = CHECK or FK violation.
    private static async Task AssertSqlUniqueViolationAsync(Func<Task> action)
    {
        var ex = await Assert.ThrowsAsync<DbUpdateException>(action);
        Assert.Contains(((SqlException)ex.InnerException!).Number, new[] { 2601, 2627 });
    }

    private static async Task AssertSqlCheckViolationAsync(Func<Task> action)
    {
        var ex = await Assert.ThrowsAsync<DbUpdateException>(action);
        Assert.Equal(547, ((SqlException)ex.InnerException!).Number);
    }
}
