using EduHub.Data.Entities;
using EduHub.Data.Configurations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<int>, int>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply entity configurations
        modelBuilder.ApplyConfiguration(new ApplicationUserConfiguration());
        modelBuilder.ApplyConfiguration(new StudentProfileConfiguration());
        modelBuilder.ApplyConfiguration(new InstructorProfileConfiguration());
        modelBuilder.ApplyConfiguration(new InstructorApplicationConfiguration());
        modelBuilder.ApplyConfiguration(new InstructorDocumentConfiguration());
        modelBuilder.ApplyConfiguration(new InstructorReviewConfiguration());
        modelBuilder.ApplyConfiguration(new CategoryConfiguration());
        modelBuilder.ApplyConfiguration(new TagConfiguration());
        modelBuilder.ApplyConfiguration(new CourseTagConfiguration());
        modelBuilder.ApplyConfiguration(new CourseConfiguration());
        modelBuilder.ApplyConfiguration(new SectionConfiguration());
        modelBuilder.ApplyConfiguration(new LessonConfiguration());
        modelBuilder.ApplyConfiguration(new VideoAssetConfiguration());
        modelBuilder.ApplyConfiguration(new EnrollmentConfiguration());
        modelBuilder.ApplyConfiguration(new NotificationConfiguration());
        modelBuilder.ApplyConfiguration(new QaQuestionConfiguration());
        modelBuilder.ApplyConfiguration(new QaAnswerConfiguration());
        modelBuilder.ApplyConfiguration(new AnnouncementConfiguration());
        modelBuilder.ApplyConfiguration(new LearningConfiguration());
        QuizConfiguration.Configure(modelBuilder);
        modelBuilder.Entity<PlatformSetting>(b =>
        {
            b.ToTable("PlatformSetting",t=>t.HasCheckConstraint("CK_PlatformSetting_Commission","[CommissionPercent] BETWEEN 0 AND 100"));
            b.Property(s=>s.Id).ValueGeneratedNever();
            b.Property(s=>s.CommissionPercent).HasPrecision(5,2);
        });
        modelBuilder.Entity<AdminAuditEntry>(b =>
        {
            b.Property(e => e.Action).HasMaxLength(80);
            b.Property(e => e.Subject).HasMaxLength(128);
            b.Property(e => e.Reason).HasMaxLength(1000);
            b.HasIndex(e => new { e.Subject, e.Id });
            b.HasOne<ApplicationUser>().WithMany().HasForeignKey(e => e.ActorId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<CourseCertificate>(b =>
        {
            b.HasKey(c => c.EnrollmentId);
            b.HasOne(c => c.Enrollment).WithOne().HasForeignKey<CourseCertificate>(c => c.EnrollmentId)
                .OnDelete(DeleteBehavior.NoAction);
            b.HasQueryFilter(c => !c.Enrollment.Course.IsDeleted);
            b.HasIndex(c => c.Code).IsUnique();
            b.Property(c => c.Code).HasMaxLength(12).IsUnicode(false);
            b.Property(c => c.Recipient).HasMaxLength(256);
            b.Property(c => c.CourseTitle).HasMaxLength(256);
            b.Property(c => c.Instructor).HasMaxLength(256);
        });
        modelBuilder.Entity<CourseReview>(b =>
        {
            b.ToTable("CourseReview", t => t.HasCheckConstraint("CK_CourseReview_Stars", "[Stars] BETWEEN 1 AND 5"));
            b.HasIndex(r => new { r.CourseId, r.StudentId }).IsUnique();
            b.Property(r => r.Body).HasMaxLength(2000);
            b.HasOne<Course>().WithMany().HasForeignKey(r => r.CourseId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne(r => r.Student).WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<ReviewVote>(b =>
        {
            b.HasKey(v => new { v.ReviewId, v.UserId });
            b.HasOne<CourseReview>().WithMany(r => r.Votes).HasForeignKey(v => v.ReviewId);
            b.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<StudentLessonState>(b =>
        {
            b.HasKey(x => new { x.EnrollmentId, x.LessonId });
            b.HasOne<Enrollment>().WithMany().HasForeignKey(x => x.EnrollmentId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<StudentLessonNote>(b =>
        {
            b.Property(x => x.Body).HasMaxLength(2000);
            b.HasIndex(x => new { x.EnrollmentId, x.LessonId });
            b.HasOne<Enrollment>().WithMany().HasForeignKey(x => x.EnrollmentId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.ApplyConfiguration(new CartConfiguration());
        modelBuilder.ApplyConfiguration(new CartItemConfiguration());
        modelBuilder.ApplyConfiguration(new CouponConfiguration());
        modelBuilder.ApplyConfiguration(new PromotionConfiguration());
        modelBuilder.ApplyConfiguration(new OrderConfiguration());
        modelBuilder.ApplyConfiguration(new OrderItemConfiguration());
        modelBuilder.ApplyConfiguration(new StripeEventConfiguration());
        modelBuilder.ApplyConfiguration(new OrderRefundConfiguration());
        modelBuilder.ApplyConfiguration(new OrderItemRefundConfiguration());
        modelBuilder.ApplyConfiguration(new CouponReservationConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentDiscrepancyConfiguration());

        LearningPathConfiguration.Configure(modelBuilder);
        modelBuilder.Entity<LessonResource>(b =>
        {
            b.ToTable("LessonResource");
            b.HasQueryFilter(x => !x.Lesson.Section.Course.IsDeleted);
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Lesson).WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Cascade);
            b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            b.Property(x => x.BlobName).HasMaxLength(512).IsRequired();
            b.HasIndex(x => x.BlobName).IsUnique();
        });

        // Ensure DateTime properties are stored as UTC
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                {
                    property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
                        v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc)));
                }
            }
        }
    }

    public DbSet<ApplicationUser> ApplicationUsers => Set<ApplicationUser>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<InstructorProfile> InstructorProfiles => Set<InstructorProfile>();
    public DbSet<InstructorApplication> InstructorApplications => Set<InstructorApplication>();
    public DbSet<InstructorDocument> InstructorDocuments => Set<InstructorDocument>();
    public DbSet<InstructorReview> InstructorReviews => Set<InstructorReview>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<CourseTag> CourseTags => Set<CourseTag>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<LessonResource> LessonResources => Set<LessonResource>();
    public DbSet<VideoAsset> VideoAssets => Set<VideoAsset>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<QaQuestion> QaQuestions => Set<QaQuestion>();
    public DbSet<QaAnswer> QaAnswers => Set<QaAnswer>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<LessonProgress> LessonProgresses => Set<LessonProgress>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<StripeEvent> StripeEvents => Set<StripeEvent>();
    public DbSet<OrderRefund> OrderRefunds => Set<OrderRefund>();
    public DbSet<OrderItemRefund> OrderItemRefunds => Set<OrderItemRefund>();
    public DbSet<CouponReservation> CouponReservations => Set<CouponReservation>();
    public DbSet<PaymentDiscrepancy> PaymentDiscrepancies => Set<PaymentDiscrepancy>();
}
