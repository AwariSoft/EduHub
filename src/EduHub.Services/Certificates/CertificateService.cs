using System.Security.Cryptography;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Common;
using EduHub.Services.Events;
using EduHub.Services.Quizzes;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Certificates;

public record CertificateDetails(string Code, string Recipient, string CourseTitle, string Instructor, DateTime CompletedAtUtc);
public record CertificateVerification(string Recipient, string CourseTitle, DateTime CompletedAtUtc);
public record CertificateCourse(int Id, string Title, bool Ready)
{
    public string? Recipient { get; init; }
    public string? Instructor { get; init; }
}

public sealed class CertificateService(ApplicationDbContext db, IClock clock) : IEventObserver<CourseCompleted>
{
    private const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    public Task OnEventAsync(CourseCompleted e, CancellationToken ct) => IssueAsync(e.StudentId, e.CourseId, ct);

    public Task<List<CertificateCourse>> CoursesAsync(int student, CancellationToken ct) =>
        (from e in db.Enrollments.AsNoTracking()
         where e.StudentId == student && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed)
         join certificate in db.Set<CourseCertificate>().AsNoTracking() on e.EnrollmentId equals certificate.EnrollmentId into issued
         from certificate in issued.DefaultIfEmpty()
         orderby e.CompletedAtUtc descending, e.Course.Title
         select new CertificateCourse(e.CourseId, certificate == null ? e.Course.Title : certificate.CourseTitle, e.Status == EnrollmentStatus.Completed)
         {
             Recipient = certificate == null ? e.Student.User.DisplayName : certificate.Recipient,
             Instructor = certificate == null ? e.Course.InstructorProfile.User.DisplayName : certificate.Instructor
         }).ToListAsync(ct);

    public async Task<CertificateDetails?> IssueAsync(int student, int courseId, CancellationToken ct)
    {
        var enrolled = db.Enrollments.Where(e => e.StudentId == student && e.CourseId == courseId && e.Status == EnrollmentStatus.Completed);
        var certificates = db.Set<CourseCertificate>();
        var existing = await certificates.AsNoTracking().SingleOrDefaultAsync(c => enrolled.Any(e => e.EnrollmentId == c.EnrollmentId),ct);
        if (existing != null) return ToDetails(existing);

        var eligible = await CourseCompletionObserver.Eligible(db,courseId)
            .Where(e => e.StudentId == student && e.Status == EnrollmentStatus.Completed && e.CompletedAtUtc != null)
            .Select(e => new { e.EnrollmentId, e.CompletedAtUtc, Recipient = e.Student.User.DisplayName,
                Title = e.Course.Title, Instructor = e.Course.InstructorProfile.User.DisplayName }).SingleOrDefaultAsync(ct);
        if (eligible == null) return null;

        for (var retry = 0; retry < 3; retry++)
        {
            var row = new CourseCertificate { EnrollmentId = eligible.EnrollmentId, Code = RandomNumberGenerator.GetString(Alphabet,12),
                Recipient = eligible.Recipient, CourseTitle = eligible.Title, Instructor = eligible.Instructor,
                CompletedAtUtc = eligible.CompletedAtUtc!.Value, IssuedAtUtc = clock.UtcNow };
            certificates.Add(row);
            try
            {
                await db.SaveChangesAsync(ct);
                return ToDetails(row);
            }
            catch (DbUpdateException ex) when (SqlErrors.IsUniqueViolation(ex))
            {
                db.Entry(row).State = EntityState.Detached;
                existing = await certificates.AsNoTracking().SingleOrDefaultAsync(c => c.EnrollmentId == eligible.EnrollmentId,ct);
                if (existing != null) return ToDetails(existing);
            }
        }
        throw new InvalidOperationException("Could not allocate a unique certificate code.");
    }

    public Task<CertificateVerification?> VerifyAsync(string? code, CancellationToken ct)
    {
        var normalized = code?.Trim().ToUpperInvariant();
        if (normalized?.Length != 12 || !normalized.All(Alphabet.Contains)) return Task.FromResult<CertificateVerification?>(null);
        return db.Set<CourseCertificate>().AsNoTracking()
            .Where(c => c.Code == normalized && c.Enrollment.Status == EnrollmentStatus.Completed)
            .Select(c => new CertificateVerification(c.Recipient,c.CourseTitle,c.CompletedAtUtc)).SingleOrDefaultAsync(ct);
    }

    private static CertificateDetails ToDetails(CourseCertificate row) =>
        new(row.Code,row.Recipient,row.CourseTitle,row.Instructor,row.CompletedAtUtc);
}
