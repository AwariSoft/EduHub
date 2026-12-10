using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduHub.Data.Configurations;

public sealed class InstructorApplicationConfiguration : IEntityTypeConfiguration<InstructorApplication>
{
    public void Configure(EntityTypeBuilder<InstructorApplication> b)
    {
        b.ToTable("InstructorApplication", t =>
        {
            t.HasCheckConstraint("CK_InstructorApplication_Status", "[Status] BETWEEN 0 AND 6");
            t.HasCheckConstraint("CK_InstructorApplication_Revision", "[Revision] > 0");
            t.HasCheckConstraint("CK_InstructorApplication_Experience", "[YearsOfExperience] BETWEEN 0 AND 80");
            t.HasCheckConstraint("CK_InstructorApplication_Terms", "([TermsVersion] IS NULL AND [TermsAcceptedAtUtc] IS NULL) OR ([TermsVersion] IS NOT NULL AND [TermsAcceptedAtUtc] IS NOT NULL)");
            t.HasCheckConstraint("CK_InstructorApplication_Lifecycle", "([Status] = 0 AND [SubmittedAtUtc] IS NULL AND [ReviewStartedAtUtc] IS NULL AND [DecidedAtUtc] IS NULL) OR " +
                "([Status] = 1 AND [SubmittedAtUtc] IS NOT NULL AND [ReviewStartedAtUtc] IS NULL AND [DecidedAtUtc] IS NULL) OR " +
                "([Status] = 2 AND [SubmittedAtUtc] IS NOT NULL AND [ReviewStartedAtUtc] IS NOT NULL AND [DecidedAtUtc] IS NULL) OR " +
                "([Status] IN (3,4,5,6) AND [SubmittedAtUtc] IS NOT NULL AND [ReviewStartedAtUtc] IS NOT NULL AND [DecidedAtUtc] IS NOT NULL)");
            t.HasCheckConstraint("CK_InstructorApplication_Timestamps", "[UpdatedAtUtc] >= [CreatedAtUtc] AND " +
                "([TermsAcceptedAtUtc] IS NULL OR ([TermsAcceptedAtUtc] >= [CreatedAtUtc] AND [TermsAcceptedAtUtc] <= [UpdatedAtUtc])) AND " +
                "([SubmittedAtUtc] IS NULL OR ([SubmittedAtUtc] >= [CreatedAtUtc] AND [SubmittedAtUtc] <= [UpdatedAtUtc])) AND " +
                "([ReviewStartedAtUtc] IS NULL OR ([ReviewStartedAtUtc] >= [SubmittedAtUtc] AND [ReviewStartedAtUtc] <= [UpdatedAtUtc])) AND " +
                "([DecidedAtUtc] IS NULL OR ([DecidedAtUtc] >= [ReviewStartedAtUtc] AND [DecidedAtUtc] <= [UpdatedAtUtc]))");
        });
        b.HasKey(x => x.Id);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ApplicantUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => new { x.ApplicantUserId, x.Revision }).IsUnique();
        // SQL Server filtered unique index: at most one open revision per applicant.
        b.HasIndex(x => x.ApplicantUserId).IsUnique().HasFilter("[Status] IN (0, 1, 2, 3)")
            .HasDatabaseName("UX_InstructorApplication_ActiveApplicant");
        b.HasIndex(x => new { x.Status, x.SubmittedAtUtc });
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.ProfessionalTitle).HasMaxLength(160).IsRequired();
        b.Property(x => x.Bio).HasMaxLength(2000).IsRequired();
        b.Property(x => x.Expertise).HasMaxLength(500).IsRequired();
        b.Property(x => x.Education).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ProfessionalExperience).HasMaxLength(2000).IsRequired();
        b.Property(x => x.TeachingExperience).HasMaxLength(2000).IsRequired();
        b.Property(x => x.TeachingLanguages).HasMaxLength(256).IsRequired();
        b.Property(x => x.EvidenceUrl).HasMaxLength(512).IsRequired();
        b.Property(x => x.TeachingDemoUrl).HasMaxLength(512).IsRequired();
        b.Property(x => x.TermsVersion).HasMaxLength(80);
    }
}

public sealed class InstructorDocumentConfiguration : IEntityTypeConfiguration<InstructorDocument>
{
    public void Configure(EntityTypeBuilder<InstructorDocument> b)
    {
        b.ToTable("InstructorDocument", t =>
        {
            t.HasCheckConstraint("CK_InstructorDocument_Type", "[DocumentType] IN (0,1)");
            t.HasCheckConstraint("CK_InstructorDocument_Size", "[SizeBytes] BETWEEN 1 AND 5242880");
            t.HasCheckConstraint("CK_InstructorDocument_Scan", "([ScanStatus] = 0 AND [ScannedAtUtc] IS NULL) OR ([ScanStatus] IN (1,2) AND [ScannedAtUtc] IS NOT NULL AND [ScannedAtUtc] >= [UploadedAtUtc])");
            t.HasCheckConstraint("CK_InstructorDocument_ContentType", "([DocumentType] = 0 AND [ContentType] = 'application/pdf') OR ([DocumentType] = 1 AND [ContentType] IN ('application/pdf','image/jpeg','image/png'))");
        });
        b.HasKey(x => x.Id);
        b.HasOne<InstructorApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => x.BlobName).IsUnique();
        b.HasIndex(x => x.ApplicationId).IsUnique().HasFilter("[DocumentType] = 0")
            .HasDatabaseName("UX_InstructorDocument_Resume");
        // A separate index covers all documents, including certificates.
        b.HasIndex(x => new { x.ApplicationId, x.DocumentType });
        b.Property(x => x.BlobName).HasMaxLength(256).IsRequired();
        b.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(64).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class InstructorReviewConfiguration : IEntityTypeConfiguration<InstructorReview>
{
    public void Configure(EntityTypeBuilder<InstructorReview> b)
    {
        b.ToTable("InstructorReview", t =>
        {
            t.HasCheckConstraint("CK_InstructorReview_Decision", "[Decision] BETWEEN 0 AND 2");
            t.HasCheckConstraint("CK_InstructorReview_Scores", "[ExperienceScore] BETWEEN 0 AND 20 AND [QualificationsScore] BETWEEN 0 AND 15 AND [PortfolioScore] BETWEEN 0 AND 25 AND [TeachingScore] BETWEEN 0 AND 30 AND [CompletenessScore] BETWEEN 0 AND 10");
            t.HasCheckConstraint("CK_InstructorReview_Approval", "[Decision] <> 0 OR ([EvidenceVerified] = 1 AND [TeachingScore] >= 20 AND ([ExperienceScore]+[QualificationsScore]+[PortfolioScore]+[TeachingScore]+[CompletenessScore]) >= 75)");
            t.HasCheckConstraint("CK_InstructorReview_Reason", "LEN(LTRIM(RTRIM([Reason]))) > 0");
        });
        b.HasKey(x => x.Id);
        b.HasOne<InstructorApplication>().WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ReviewerUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => x.ApplicationId).IsUnique();
        b.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
    }
}
