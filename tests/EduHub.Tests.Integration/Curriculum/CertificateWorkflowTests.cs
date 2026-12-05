using System.Net;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using EduHub.Services.Certificates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduHub.Tests.Integration.Curriculum;

public partial class MediaSecurityTests
{
    [Fact]
    public async Task Certificates_enforce_completion_and_quizzes_and_publish_only_snapshot_fields()
    {
        var owner = await CreateInstructorAsync(InstructorApprovalStatus.Approved);
        var course = await SeedCourseAsync(owner.Id, CourseStatus.Published);
        var email = $"certificate-{Guid.NewGuid():N}@eduhub.test";
        var student = await _factory.CreateUserAsync(email, RoleNames.Student, true);
        using var client = await SignInAsync(new Account(student,email));
        var download = $"/Student/Certificates/Download?courseId={course.CourseId}";
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(download)).StatusCode);
        var enrollment = await _factory.QueryAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var row = db.Add(new Enrollment { StudentId = student, CourseId = course.CourseId, EnrolledAtUtc = DateTime.UtcNow,
                Status = EnrollmentStatus.Completed, CompletedAtUtc = DateTime.UtcNow }).Entity;
            await db.SaveChangesAsync();
            foreach (var lesson in new[] { course.LessonA1,course.LessonA2,course.LessonB1 })
                db.Add(new LessonProgress { EnrollmentId = row.EnrollmentId,LessonId = lesson });
            db.Add(new Quiz { CourseId = course.CourseId,Title = "Required assessment",IsRequired = true,PassingScorePercent = 70 });
            await db.SaveChangesAsync();
            return row.EnrollmentId;
        });
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(download)).StatusCode);
        await _factory.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var quiz = await db.Set<Quiz>().SingleAsync(q => q.CourseId == course.CourseId);
            db.Add(new QuizAttempt { EnrollmentId = enrollment, QuizId = quiz.Id, StartedAtUtc = DateTime.UtcNow,
                SubmittedAtUtc = DateTime.UtcNow, ScorePercent = 80, Passed = true });
            await db.SaveChangesAsync();
        });
        Task<CertificateDetails?> Issue() => _factory.QueryAsync(sp => sp.GetRequiredService<CertificateService>().IssueAsync(student,course.CourseId,default));
        var issued = await Task.WhenAll(Issue(),Issue());
        var cert = Assert.IsType<CertificateDetails>(issued[0]);
        Assert.Equal(cert,issued[1]);
        using var response = await client.GetAsync(download);
        response.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf",response.Content.Headers.ContentType?.MediaType);
        var pdf = await response.Content.ReadAsByteArrayAsync();
        Assert.True(pdf.AsSpan().StartsWith("%PDF-"u8));
        using var anonymous = NewClient();
        var valid = await anonymous.GetStringAsync("/certificates/verify?code="+cert.Code.ToLowerInvariant());
        Assert.Contains("Valid certificate",valid);
        Assert.Contains(cert.Recipient,valid);
        Assert.DoesNotContain(email,valid);
        Assert.Contains("No valid certificate",await anonymous.GetStringAsync("/certificates/verify?code=invalid"));
    }
}
