using System.Text.RegularExpressions;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

if (args.Length != 3 || !Regex.IsMatch(args[0], "^[a-f0-9]{32}$"))
    throw new ArgumentException("Run Start-EduHubDemo.ps1 with a fresh demonstration ID.");

var id = args[0];
var mediaPath = args[1];
var password = Environment.GetEnvironmentVariable("EDUHUB_DEMO_PASSWORD")
    ?? throw new InvalidOperationException("Missing disposable demo password.");
var connection = new SqlConnectionStringBuilder
{
    DataSource = @"(localdb)\MSSQLLocalDB",
    InitialCatalog = "EduHub_GraduationDemo_" + id,
    IntegratedSecurity = true,
    TrustServerCertificate = true
};
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
    .UseSqlServer(connection.ConnectionString).Options);
await using (var master = new SqlConnection(new SqlConnectionStringBuilder(connection.ConnectionString) { InitialCatalog = "master" }.ConnectionString))
{
    await master.OpenAsync();
    await using var command = new SqlCommand("SELECT DB_ID(@name)", master);
    command.Parameters.AddWithValue("@name", connection.InitialCatalog);
    if (await command.ExecuteScalarAsync() is int) throw new InvalidOperationException("Demo database already exists.");
}
await db.Database.MigrateAsync();
var videoContainer = new BlobServiceClient("UseDevelopmentStorage=true").GetBlobContainerClient("graduation-" + id);
await videoContainer.CreateAsync(PublicAccessType.None);

var clock = DateTime.UtcNow;
var student = await Account("Student");
var instructor = await Account("Instructor");
var admin = await Account("Admin");
db.Add(new StudentProfile { StudentId = student.Id });
db.Add(new InstructorProfile { InstructorProfileId = instructor.Id, ApprovalStatus = InstructorApprovalStatus.Approved, AppliedAtUtc = clock });
var category = new Category { Name = "Software development", Slug = "software-development" };
var learn = MakeCourse("Learn C# with EduHub", "GC01", CourseStatus.Published);
var pending = MakeCourse("API Design for Review", "GC02", CourseStatus.PendingApproval);
var paid = MakeCourse("Database Design Workshop", "GC03", CourseStatus.Published, 100);
var buy = MakeCourse("ASP.NET Core Lab", "GC04", CourseStatus.Published, 40);
db.AddRange(learn,pending,paid,buy);
await db.SaveChangesAsync();
foreach (var course in new[] { learn,pending,paid,buy })
{
    var lesson = course.Sections.Single().Lessons.Single();
    var blob = course.Slug + ".mp4";
    await videoContainer.GetBlobClient(blob).UploadAsync(mediaPath,
        new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = "video/mp4" } });
    var thumbnail = EduHub.Services.Courses.CourseThumbnailKey.New();
    File.Copy(args[2], Path.Combine(Path.GetDirectoryName(args[2])!,thumbnail));
    course.ThumbnailPath = thumbnail;
    db.Add(new VideoAsset { LessonId = lesson.LessonId, Status = VideoStatus.Ready,
        UploadBlobName = course.Slug + "-raw.mp4", VideoBlobName = blob, SourceContentType = "video/mp4",
        ExpectedSizeBytes = new FileInfo(mediaPath).Length, DurationSeconds = 12, CreatedAtUtc = clock, UpdatedAtUtc = clock, UploadExpiresAtUtc = clock });
}
AddQuiz(learn, learn.Sections.Single().SectionId, "Section quiz");
AddQuiz(learn, null, "Final quiz");
var order = new Order { StudentId = student.Id, ReceiptNumber = "EH-DEMO-001", Status = OrderStatus.PartiallyRefunded,
    Currency = "USD", ListTotal = 100, Total = 100, CommissionPercent = 20, CreatedAtUtc = clock.AddDays(-2),
    PaidAtUtc = clock.AddDays(-2), RefundedTotal = 20, RefundedAtUtc = clock.AddDays(-1) };
var line = new OrderItem { CourseId = paid.CourseId, CourseTitle = paid.Title, LineNumber = 1,
    ListPrice = 100, PricePaid = 100, CommissionPercent = 20, PlatformFee = 20, InstructorEarning = 80, InstructorProfileId = instructor.Id };
order.Items.Add(line);
db.Add(new OrderRefund { Order = order, Currency = "USD", StripeRefundId = "re_demo_" + id,
    Amount = 20, CreatedAtUtc = clock.AddDays(-1), ItemRefunds = [new OrderItemRefund { OrderItem = line, Amount = 20,
        PlatformFeeReversed = 4, InstructorEarningReversed = 16 }] });
var awardEnrollment = new Enrollment { StudentId = student.Id, CourseId = paid.CourseId, OrderId = null,
    EnrolledAtUtc = clock.AddDays(-2), CompletedAtUtc = clock.AddDays(-1), Status = EnrollmentStatus.Completed, PricePaid = 100 };
db.Add(awardEnrollment);
await db.SaveChangesAsync();
awardEnrollment.OrderId = order.OrderId;
db.Add(new LessonProgress { EnrollmentId = awardEnrollment.EnrollmentId, LessonId = paid.Sections.Single().Lessons.Single().LessonId, CompletedAtUtc = clock.AddDays(-1) });
db.Add(new Notification { UserId = admin.Id, Type = NotificationType.Approval, Title = "Course awaiting review",
    Body = pending.Title, LinkUrl = $"/Admin/CourseApprovals/Details/{pending.CourseId}", CreatedAtUtc = clock });
await db.SaveChangesAsync();

Console.WriteLine($"Demo catalog: /courses/{learn.CourseId}, paid cart course: /courses/{buy.CourseId}");
Console.WriteLine($"Demo approval: /Admin/CourseApprovals/Details/{pending.CourseId}");
Console.WriteLine($"Database: {connection.InitialCatalog}");

async Task<ApplicationUser> Account(string role)
{
    var email = role.ToLowerInvariant() + "@demo.eduhub.test";
    var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true,
        DisplayName = "Demo " + role, NormalizedEmail = email.ToUpperInvariant(), NormalizedUserName = email.ToUpperInvariant(),
        SecurityStamp = Guid.NewGuid().ToString(), CreatedAtUtc = clock };
    user.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(user,password);
    var entry = new IdentityRole<int>(role) { NormalizedName = role.ToUpperInvariant() };
    db.AddRange(user,entry);
    await db.SaveChangesAsync();
    db.Add(new IdentityUserRole<int> { UserId = user.Id, RoleId = entry.Id });
    await db.SaveChangesAsync();
    return user;
}

Course MakeCourse(string title,string code,CourseStatus status,decimal price=0) => new()
{
    Title = title, Code = code, Slug = code.ToLowerInvariant(), Description = "Disposable graduation demonstration course.",
    Category = category, InstructorProfileId = instructor.Id, Status = status, Price = price, CreatedAtUtc = clock,
    UpdatedAtUtc = clock, PublishedAtUtc = status == CourseStatus.Published ? clock : null,
    Sections = [new Section { Title = "Getting started", Lessons = [new Lesson { Title = "Introduction", DurationSeconds = 12 }] }]
};

void AddQuiz(Course course,int? sectionId,string title) => db.Add(new Quiz
{
    CourseId = course.CourseId, SectionId = sectionId, Title = title, IsRequired = true, PassingScorePercent = 70,
    Questions = [new QuizQuestion { Type = QuestionType.TrueFalse, Text = "This course uses the EduHub learning workspace.",
        Explanation = "The lesson runs in the EduHub workspace.", Points = 1, Options =
            [new QuizOption { Text = "True", IsCorrect = true }, new QuizOption { Text = "False" }] }]
});
