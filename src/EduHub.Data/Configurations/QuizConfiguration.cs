using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Data.Configurations;

internal static class QuizConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<Quiz>(b =>
        {
            b.ToTable("Quiz", t => t.HasCheckConstraint("CK_Quiz_PassingScore", "[PassingScorePercent] BETWEEN 1 AND 100"));
            b.Property(x => x.Title).HasMaxLength(160);
            b.HasIndex(x => x.CourseId).IsUnique().HasFilter("[SectionId] IS NULL");
            b.HasIndex(x => x.SectionId).IsUnique().HasFilter("[SectionId] IS NOT NULL");
            b.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Section>().WithMany().HasForeignKey(x => x.SectionId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<QuizQuestion>(b =>
        {
            b.Property(x => x.Text).HasMaxLength(2000);
            b.Property(x => x.Explanation).HasMaxLength(2000);
            b.HasOne<Quiz>().WithMany(x => x.Questions).HasForeignKey(x => x.QuizId);
        });
        model.Entity<QuizOption>(b =>
        {
            b.Property(x => x.Text).HasMaxLength(500);
            b.HasOne<QuizQuestion>().WithMany(x => x.Options).HasForeignKey(x => x.QuizQuestionId);
        });
        model.Entity<QuizAttempt>(b =>
        {
            b.HasIndex(x => new { x.EnrollmentId, x.QuizId }).IsUnique().HasFilter("[SubmittedAtUtc] IS NULL");
            b.HasOne<Enrollment>().WithMany().HasForeignKey(x => x.EnrollmentId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Quiz>().WithMany().HasForeignKey(x => x.QuizId).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<QuizAttemptAnswer>(b =>
        {
            b.Property(x => x.Response).HasMaxLength(500);
            b.HasIndex(x => new { x.QuizAttemptId, x.QuizQuestionId }).IsUnique();
            b.HasOne<QuizAttempt>().WithMany(x => x.Answers).HasForeignKey(x => x.QuizAttemptId);
            b.HasOne<QuizQuestion>().WithMany().HasForeignKey(x => x.QuizQuestionId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
