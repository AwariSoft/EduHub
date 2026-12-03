using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduHub.Data.Configurations;

public class StudentProfileConfiguration : IEntityTypeConfiguration<StudentProfile>
{
    public void Configure(EntityTypeBuilder<StudentProfile> builder)
    {
        builder.HasKey(p => p.StudentId);
        builder.Property(p => p.StudentId).ValueGeneratedNever();
        builder.Property(p => p.Preferences).HasMaxLength(2000);
        builder.HasOne(p => p.User)
            .WithOne()
            .HasForeignKey<StudentProfile>(p => p.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class InstructorProfileConfiguration : IEntityTypeConfiguration<InstructorProfile>
{
    public void Configure(EntityTypeBuilder<InstructorProfile> builder)
    {
        builder.HasKey(p => p.InstructorProfileId);
        builder.Property(p => p.InstructorProfileId).ValueGeneratedNever();
        builder.Property(p => p.Bio).HasMaxLength(2000);
        builder.Property(p => p.ProfessionalTitle).HasMaxLength(160);
        builder.Property(p => p.Expertise).HasMaxLength(500);
        builder.Property(p => p.WebsiteUrl).HasMaxLength(512);
        builder.Property(p => p.LinkedInUrl).HasMaxLength(512);
        builder.Property(p => p.GitHubUrl).HasMaxLength(512);
        builder.Property(p => p.ApprovalStatus).HasConversion<int>().IsRequired();
        builder.Property(p => p.AppliedAtUtc).IsRequired();
        builder.HasOne(p => p.User)
            .WithOne()
            .HasForeignKey<InstructorProfile>(p => p.InstructorProfileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
