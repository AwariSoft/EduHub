using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduHub.Data.Configurations;

// Delete behaviour follows physical-model §3: only QaAnswer→QaQuestion cascades (and CourseTag→Course); everything else is NoAction.
public class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.ToTable("Enrollment", t =>
        {
            t.HasCheckConstraint("CK_Enrollment_Status", "[Status] IN (0,1,2,3)");
            t.HasCheckConstraint("CK_Enrollment_PricePaid_Nonneg", "[PricePaid] >= 0");
            // Revocation metadata is present exactly when status is Revoked.
            t.HasCheckConstraint("CK_Enrollment_Revoked_Consistency",
                "([Status] = 3 AND [RevokedAtUtc] IS NOT NULL) OR ([Status] <> 3 AND [RevokedAtUtc] IS NULL)");
        });

        builder.HasKey(e => e.EnrollmentId);
        builder.Property(e => e.Status).HasConversion<byte>().IsRequired();
        builder.Property(e => e.PricePaid).HasPrecision(19, 4).IsRequired();
        builder.Property(e => e.EnrolledAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(e => e.RevokedReason).HasMaxLength(256);

        // Matches Course's soft-delete filter so required-relationship queries stay consistent (BR-22).
        builder.HasQueryFilter(e => !e.Course.IsDeleted);

        // Unique index enforces one enrolment per student and course; it also serves duplicate detection.
        builder.HasIndex(e => new { e.StudentId, e.CourseId }).IsUnique()
            .HasDatabaseName("UX_Enrollment_StudentId_CourseId");
        builder.HasIndex(e => e.StudentId).HasDatabaseName("IX_Enrollment_StudentId");
        builder.HasIndex(e => new { e.CourseId, e.Status }).HasDatabaseName("IX_Enrollment_Course_Status");
        builder.HasIndex(e => e.OrderId).HasDatabaseName("IX_Enrollment_OrderId");

        builder.HasOne(e => e.Student)
            .WithMany()
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(e => e.Course)
            .WithMany()
            .HasForeignKey(e => e.CourseId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(e => e.Order)
            .WithMany()
            .HasForeignKey(e => e.OrderId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notification", t =>
            t.HasCheckConstraint("CK_Notification_Type", "[Type] IN (0,1,2,3,4,5,6)"));

        builder.HasKey(n => n.NotificationId);
        builder.Property(n => n.Type).HasConversion<byte>().IsRequired();
        builder.Property(n => n.Title).HasMaxLength(256).IsRequired();
        builder.Property(n => n.Body).HasMaxLength(1000).IsRequired();
        builder.Property(n => n.LinkUrl).HasMaxLength(512);
        builder.Property(n => n.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasIndex(n => new { n.UserId, n.ReadAtUtc, n.CreatedAtUtc }).HasDatabaseName("IX_Notification_User");
        builder.HasOne(n => n.User)
            .WithMany()
            .HasForeignKey(n => n.UserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class QaQuestionConfiguration : IEntityTypeConfiguration<QaQuestion>
{
    public void Configure(EntityTypeBuilder<QaQuestion> builder)
    {
        builder.ToTable("QaQuestion");
        builder.HasKey(q => q.QaQuestionId);
        builder.Property(q => q.Title).HasMaxLength(256).IsRequired();
        builder.Property(q => q.Body).HasMaxLength(5000).IsRequired();
        builder.Property(q => q.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasQueryFilter(q => !q.Course.IsDeleted);
        builder.HasIndex(q => new { q.CourseId, q.CreatedAtUtc }).HasDatabaseName("IX_QaQuestion_Course_CreatedAt");
        builder.HasIndex(q => q.StudentId).HasDatabaseName("IX_QaQuestion_StudentId");
        builder.HasOne(q => q.Course)
            .WithMany()
            .HasForeignKey(q => q.CourseId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne(q => q.Student)
            .WithMany()
            .HasForeignKey(q => q.StudentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class QaAnswerConfiguration : IEntityTypeConfiguration<QaAnswer>
{
    public void Configure(EntityTypeBuilder<QaAnswer> builder)
    {
        builder.ToTable("QaAnswer");
        builder.HasKey(a => a.QaAnswerId);
        builder.Property(a => a.Body).HasMaxLength(5000).IsRequired();
        builder.Property(a => a.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasQueryFilter(a => !a.Question.Course.IsDeleted);
        builder.HasIndex(a => new { a.QaQuestionId, a.CreatedAtUtc }).HasDatabaseName("IX_QaAnswer_Question_CreatedAt");
        builder.HasOne(a => a.Question)
            .WithMany(q => q.Answers)
            .HasForeignKey(a => a.QaQuestionId)
            .OnDelete(DeleteBehavior.Cascade);
        // Deviation from physical model: author is an identity user so admins can answer (BR-27).
        builder.HasOne(a => a.AuthorUser)
            .WithMany()
            .HasForeignKey(a => a.AuthorUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> builder)
    {
        builder.ToTable("Announcement");
        builder.HasKey(a => a.AnnouncementId);
        builder.Property(a => a.Title).HasMaxLength(256).IsRequired();
        builder.Property(a => a.Body).HasMaxLength(5000).IsRequired();
        builder.Property(a => a.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(a => a.UpdatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasQueryFilter(a => !a.Course.IsDeleted);
        builder.HasIndex(a => new { a.CourseId, a.CreatedAtUtc }).HasDatabaseName("IX_Announcement_Course");
        builder.HasOne(a => a.Course)
            .WithMany()
            .HasForeignKey(a => a.CourseId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
