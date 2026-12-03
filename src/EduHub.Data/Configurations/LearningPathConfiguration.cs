using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
namespace EduHub.Data.Configurations;
public static class LearningPathConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        var p = model.Entity<LearningPath>();
        p.ToTable("LearningPath", t => t.HasCheckConstraint("CK_LearningPath_Level", "[Level] IN (0,1,2)"));
        p.HasKey(x => x.Id);
        p.Property(x => x.Level).HasConversion<byte>().IsRequired();
        p.Property(x => x.Title).HasMaxLength(160).IsRequired();
        p.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        p.Property(x => x.Track).HasMaxLength(100).IsRequired();
        p.Property(x => x.TargetRole).HasMaxLength(160).IsRequired();
        p.Property(x => x.Skills).HasMaxLength(1000).IsRequired();
        p.HasIndex(x => new { x.IsPublished, x.Track });
        var c = model.Entity<LearningPathCourse>();
        c.ToTable("LearningPathCourse", t => t.HasCheckConstraint("CK_LearningPathCourse_Order", "[SortOrder] > 0"));
        c.HasKey(x => new { x.LearningPathId, x.CourseId });
        c.HasIndex(x => new { x.LearningPathId, x.SortOrder }).IsUnique();
        c.HasOne(x => x.LearningPath).WithMany(x => x.Courses).HasForeignKey(x => x.LearningPathId).OnDelete(DeleteBehavior.NoAction);
        c.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.NoAction);
        // A hidden course is never returned from a path query. All-path visibility is checked separately.
        c.HasQueryFilter(x => !x.Course.IsDeleted);
        var s = model.Entity<StudentLearningPath>();
        s.ToTable("StudentLearningPath");
        s.HasKey(x => new { x.StudentId, x.LearningPathId });
        s.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.NoAction);
        s.HasOne(x => x.LearningPath).WithMany().HasForeignKey(x => x.LearningPathId).OnDelete(DeleteBehavior.NoAction);
    }
}
