using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduHub.Data.Configurations;

public class VideoAssetConfiguration : IEntityTypeConfiguration<VideoAsset>
{
    public void Configure(EntityTypeBuilder<VideoAsset> b)
    {
        b.ToTable("VideoAsset", t =>
        {
            t.HasCheckConstraint("CK_VideoAsset_Status", "[Status] BETWEEN 0 AND 5");
            t.HasCheckConstraint("CK_VideoAsset_Attempts", "[Attempts] >= 0");
            t.HasCheckConstraint("CK_VideoAsset_ExpectedSize", "[ExpectedSizeBytes] > 0");
            t.HasCheckConstraint("CK_VideoAsset_SourceSize", "[SourceSizeBytes] IS NULL OR [SourceSizeBytes] > 0");
            t.HasCheckConstraint("CK_VideoAsset_Duration", "[DurationSeconds] IS NULL OR [DurationSeconds] >= 1");
        });

        b.HasKey(v => v.VideoAssetId);

        // One video per lesson. Replacement reuses this row.
        b.HasIndex(v => v.LessonId).IsUnique().HasDatabaseName("UX_VideoAsset_LessonId");
        b.HasIndex(v => new { v.Status, v.UpdatedAtUtc }).HasDatabaseName("IX_VideoAsset_Status_UpdatedAtUtc");

        b.Property(v => v.Status).HasConversion<byte>();
        b.Property(v => v.UploadBlobName).HasMaxLength(100).IsRequired();
        b.Property(v => v.VideoBlobName).HasMaxLength(100);
        b.Property(v => v.PosterBlobName).HasMaxLength(100);
        b.Property(v => v.SourceContentType).HasMaxLength(64).IsRequired();
        b.Property(v => v.LastError).HasMaxLength(1000);
        b.Property(v => v.ExpectedSizeBytes).IsRequired();
        b.Property(v => v.UploadExpiresAtUtc).HasColumnType("datetime2(3)");
        b.Property(v => v.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(v => v.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(v => v.RowVersion).IsRowVersion();

        // Lessons use NoAction deletes (physical model). The lesson service removes the video row first.
        b.HasOne(v => v.Lesson)
            .WithOne()
            .HasForeignKey<VideoAsset>(v => v.LessonId)
            .OnDelete(DeleteBehavior.NoAction);

        // Videos of soft-deleted courses are hidden, matching Lesson.
        b.HasQueryFilter(v => !v.Lesson.Section.Course.IsDeleted);
    }
}
