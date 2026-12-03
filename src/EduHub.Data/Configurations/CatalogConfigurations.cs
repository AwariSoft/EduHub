using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduHub.Data.Configurations;

// Delete behaviour follows physical-model §3: only CourseTag→Course cascades; everything else is NoAction.
public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Category");
        builder.HasKey(c => c.CategoryId);
        builder.Property(c => c.Name).HasMaxLength(256).IsRequired();
        builder.Property(c => c.Slug).HasMaxLength(64).IsRequired();
        builder.HasIndex(c => c.Slug).IsUnique();
        builder.HasIndex(c => c.ParentCategoryId).HasDatabaseName("IX_Category_ParentCategoryId");
        builder.HasOne(c => c.ParentCategory)
            .WithMany(c => c.Children)
            .HasForeignKey(c => c.ParentCategoryId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("Tag");
        builder.HasKey(t => t.TagId);
        builder.Property(t => t.Name).HasMaxLength(64).IsRequired();
        builder.HasIndex(t => t.Name).IsUnique();
    }
}

public class CourseTagConfiguration : IEntityTypeConfiguration<CourseTag>
{
    public void Configure(EntityTypeBuilder<CourseTag> builder)
    {
        builder.ToTable("CourseTag");
        builder.HasKey(ct => new { ct.CourseId, ct.TagId });
        // Matches Course's soft-delete filter so required-relationship queries stay consistent (BR-22).
        builder.HasQueryFilter(ct => !ct.Course.IsDeleted);
        builder.HasOne(ct => ct.Course)
            .WithMany(c => c.CourseTags)
            .HasForeignKey(ct => ct.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(ct => ct.Tag)
            .WithMany(t => t.CourseTags)
            .HasForeignKey(ct => ct.TagId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Course", t =>
        {
            t.HasCheckConstraint("CK_Course_Price_Nonneg", "[Price] >= 0");
            t.HasCheckConstraint("CK_Course_Status", "[Status] IN (0,1,2,3,4)");
            t.HasCheckConstraint("CK_Course_Level", "[Level] IN (0,1,2)");
            t.HasCheckConstraint("CK_Course_AverageRating", "[AverageRating] BETWEEN 0 AND 5");
        });

        builder.HasKey(c => c.CourseId);
        builder.Property(c => c.Code).HasMaxLength(64).IsRequired();
        builder.Property(c => c.Slug).HasMaxLength(64).IsRequired();
        builder.Property(c => c.Title).HasMaxLength(256).IsRequired();
        builder.Property(c => c.Description).IsRequired();
        builder.Property(c => c.ShortDescription).HasMaxLength(500);
        builder.Property(c => c.Language).HasMaxLength(16);
        // Money uses DECIMAL(19,4) per physical-model §1 (see docs/database/migrations/002-catalog-review.md).
        builder.Property(c => c.Price).HasPrecision(19, 4).IsRequired();
        builder.Property(c => c.Level).HasConversion<byte>().IsRequired();
        builder.Property(c => c.Status).HasConversion<byte>().IsRequired();
        builder.Property(c => c.ThumbnailPath).HasMaxLength(512);
        builder.Property(c => c.AverageRating).HasPrecision(3, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(c => c.ReviewCount).HasDefaultValue(0).IsRequired();
        builder.Property(c => c.IsDeleted).HasDefaultValue(false).IsRequired();
        builder.Property(c => c.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(c => c.UpdatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(c => c.RowVersion).IsRowVersion();

        builder.HasIndex(c => c.Code).IsUnique();
        builder.HasIndex(c => c.Slug).IsUnique();
        builder.HasIndex(c => new { c.CategoryId, c.Status, c.Level })
            .HasDatabaseName("IX_Course_CategoryId_Status_Level");
        builder.HasIndex(c => new { c.Level, c.Status })
            .HasDatabaseName("IX_Course_Level_Status");

        // BR-22: soft-deleted courses are hidden from every query by default.
        builder.HasQueryFilter(CourseQueryFilters.SoftDelete, c => !c.IsDeleted);

        builder.HasOne(c => c.InstructorProfile)
            .WithMany()
            .HasForeignKey(c => c.InstructorProfileId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(c => c.Category)
            .WithMany(c => c.Courses)
            .HasForeignKey(c => c.CategoryId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class SectionConfiguration : IEntityTypeConfiguration<Section>
{
    public void Configure(EntityTypeBuilder<Section> builder)
    {
        builder.ToTable("Section");
        builder.HasKey(s => s.SectionId);
        builder.Property(s => s.Title).HasMaxLength(256).IsRequired();
        // Matches Course's soft-delete filter (BR-22).
        builder.HasQueryFilter(s => !s.Course.IsDeleted);
        builder.HasIndex(s => new { s.CourseId, s.OrderIndex })
            .HasDatabaseName("IX_Section_CourseId_OrderIndex");
        builder.HasOne(s => s.Course)
            .WithMany(c => c.Sections)
            .HasForeignKey(s => s.CourseId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> builder)
    {
        builder.ToTable("Lesson", t =>
            t.HasCheckConstraint("CK_Lesson_DurationSeconds", "[DurationSeconds] >= 1"));

        builder.HasKey(l => l.LessonId);
        builder.Property(l => l.Title).HasMaxLength(256).IsRequired();
        // Section carries the soft-delete filter via its Course, so Lesson must match it (BR-22).
        builder.HasQueryFilter(l => !l.Section.Course.IsDeleted);
        builder.Property(l => l.Description).HasMaxLength(5000);
        builder.Property(l => l.VideoUrl).HasMaxLength(2048);
        builder.HasIndex(l => new { l.SectionId, l.OrderIndex })
            .HasDatabaseName("IX_Lesson_SectionId_OrderIndex");
        builder.HasOne(l => l.Section)
            .WithMany(s => s.Lessons)
            .HasForeignKey(l => l.SectionId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
