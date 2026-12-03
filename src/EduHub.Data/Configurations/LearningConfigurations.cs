using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduHub.Data.Configurations;

// Delete behaviour follows physical-model §3: progress rows are NoAction on both sides, so the service removes them before a lesson or enrolment is deleted.
public class LearningConfiguration : IEntityTypeConfiguration<LessonProgress>
{
    public void Configure(EntityTypeBuilder<LessonProgress> builder)
    {
        builder.ToTable("LessonProgress");

        builder.HasKey(p => p.LessonProgressId);
        builder.Property(p => p.CompletedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");

        // Mirrors the Enrollment and Lesson soft-delete filters so required relationships stay consistent (BR-22).
        builder.HasQueryFilter(p => !p.Enrollment.Course.IsDeleted);

        // One completion per lesson within an enrolment; also serves enrolment-scoped progress lookups.
        builder.HasIndex(p => new { p.EnrollmentId, p.LessonId }).IsUnique()
            .HasDatabaseName("UX_LessonProgress_Enrollment_Lesson");
        builder.HasIndex(p => p.LessonId).HasDatabaseName("IX_LessonProgress_LessonId");

        builder.HasOne(p => p.Enrollment)
            .WithMany()
            .HasForeignKey(p => p.EnrollmentId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(p => p.Lesson)
            .WithMany()
            .HasForeignKey(p => p.LessonId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
