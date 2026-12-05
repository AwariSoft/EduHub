using System.ComponentModel.DataAnnotations;
using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Common;
using EduHub.Services.Events;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Enrollments;

public sealed record EnrollmentResult(int EnrollmentId, bool Created);

public interface IEnrollmentService
{
    /// <summary>Enrols a student in a published free course. Idempotent: a repeat request returns the existing enrolment.</summary>
    Task<EnrollmentResult> EnrollFreeAsync(int studentId, int courseId, CancellationToken ct = default);

    /// <summary>True when the student holds an Active or Completed enrolment in the course.</summary>
    Task<bool> IsEnrolledAsync(int studentId, int courseId, CancellationToken ct = default);

    /// <summary>Enrols after a verified paid order. Verified orders only: pricePaid must come from the server-side order, never from the client.</summary>
    Task<EnrollmentResult> GrantPaidAsync(int orderId, int studentId, int courseId, string courseTitle, decimal pricePaid, CancellationToken ct = default);
}

public class EnrollmentService : IEnrollmentService
{
    private readonly ApplicationDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IEventPublisher _events;

    public EnrollmentService(ApplicationDbContext db, IUnitOfWork uow, IClock clock, IEventPublisher events)
    {
        _db = db;
        _uow = uow;
        _clock = clock;
        _events = events;
    }

    public async Task<EnrollmentResult> EnrollFreeAsync(int studentId, int courseId, CancellationToken ct = default)
    {
        EnrollmentResult result;
        string courseTitle;
        // Serialize the public-state check and grant with unpublish, submission and content authoring.
        await using (var tx = await _db.Database.BeginTransactionAsync(ct))
        {
            var course = await _db.Courses.FromSqlInterpolated($"SELECT * FROM dbo.Course WITH (UPDLOCK,HOLDLOCK) WHERE CourseId={courseId}")
                .AsNoTracking().Select(c => new { c.Title, c.Status, c.Price, c.InstructorProfileId })
                .SingleOrDefaultAsync(ct) ?? throw new NotFoundException();
            if (course.Status != CourseStatus.Published) throw new NotFoundException();
            if (course.InstructorProfileId == studentId) throw new ForbiddenException("Instructors cannot enrol in their own courses.");
            if (course.Price != 0m) throw new ValidationException("This course is paid. Paid enrolment is not available yet.");
            courseTitle = course.Title;
            result = await GrantAsync(null, studentId, courseId, courseTitle, 0m, ct, publish: false);
            await tx.CommitAsync(ct);
        }
        if (result.Created)
            await _events.PublishAsync(new EnrollmentCreated(result.EnrollmentId, studentId, courseId, courseTitle, _clock.UtcNow), ct);
        return result;
    }

    /// <summary>
    /// Creates the enrolment once. Shared by free enrolment (no order) and verified paid orders (the price must come
    /// from the server-side order, never from the client). Idempotent under races via the unique index.
    /// </summary>
    private async Task<EnrollmentResult> GrantAsync(int? orderId, int studentId, int courseId, string courseTitle, decimal pricePaid, CancellationToken ct, bool publish = true)
    {
        var existing = await FindEnrollmentAsync(studentId, courseId, ct);
        if (existing is { } row)
        {
            if (row.Status != EnrollmentStatus.Revoked)
                return new EnrollmentResult(row.EnrollmentId, false);
            // Only a paid order restores a revoked enrolment; a revoked free enrolment is not re-granted.
            if (orderId is null)
                throw new ForbiddenException("This enrolment was revoked and cannot be restored.");
            return await ReactivateAsync(row.EnrollmentId, studentId, courseId, orderId.Value, courseTitle, pricePaid, ct);
        }

        var enrollment = new Enrollment
        {
            StudentId = studentId,
            CourseId = courseId,
            OrderId = orderId,
            Status = EnrollmentStatus.Active,
            PricePaid = pricePaid,
            EnrolledAtUtc = _clock.UtcNow,
        };
        _db.Enrollments.Add(enrollment);

        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (SqlErrors.IsUniqueViolation(ex))
        {
            // A concurrent request won the unique index (UX_Enrollment_StudentId_CourseId): treat as idempotent.
            _db.Entry(enrollment).State = EntityState.Detached;
            var raced = await FindEnrollmentAsync(studentId, courseId, ct);
            if (raced is { } racedRow)
                return new EnrollmentResult(racedRow.EnrollmentId, false);
            throw;
        }

        if (publish) await _events.PublishAsync(new EnrollmentCreated(enrollment.EnrollmentId, studentId, courseId, courseTitle, _clock.UtcNow), ct);
        return new EnrollmentResult(enrollment.EnrollmentId, true);
    }

    public Task<EnrollmentResult> GrantPaidAsync(int orderId, int studentId, int courseId, string courseTitle, decimal pricePaid, CancellationToken ct = default) =>
        GrantAsync(orderId, studentId, courseId, courseTitle, pricePaid, ct);

    public Task<bool> IsEnrolledAsync(int studentId, int courseId, CancellationToken ct = default) =>
        _db.Enrollments.AsNoTracking().AnyAsync(e => e.StudentId == studentId && e.CourseId == courseId
            && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed), ct);

    /// <summary>
    /// Restores a revoked enrolment for a repurchase. The same row is reused so its id and history stay stable.
    /// The update is conditional on Revoked; a row that changed meanwhile is reported as already enrolled.
    /// </summary>
    private async Task<EnrollmentResult> ReactivateAsync(int enrollmentId, int studentId, int courseId, int orderId, string courseTitle, decimal pricePaid, CancellationToken ct)
    {
        // Completed stays Completed if the course had been finished before the refund.
        var reactivated = await _db.Enrollments
            .Where(e => e.EnrollmentId == enrollmentId && e.Status == EnrollmentStatus.Revoked)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Status, e => e.CompletedAtUtc != null ? EnrollmentStatus.Completed : EnrollmentStatus.Active)
                .SetProperty(e => e.OrderId, (int?)orderId)
                .SetProperty(e => e.PricePaid, pricePaid)
                .SetProperty(e => e.RevokedAtUtc, (DateTime?)null)
                .SetProperty(e => e.RevokedReason, (string?)null), ct);
        if (reactivated == 0)
            return new EnrollmentResult(enrollmentId, false);

        await _events.PublishAsync(new EnrollmentCreated(enrollmentId, studentId, courseId, courseTitle, _clock.UtcNow), ct);
        return new EnrollmentResult(enrollmentId, true);
    }

    private Task<EnrollmentRef?> FindEnrollmentAsync(int studentId, int courseId, CancellationToken ct) =>
        _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.CourseId == courseId)
            .Select(e => new EnrollmentRef(e.EnrollmentId, e.Status))
            .FirstOrDefaultAsync(ct);

    private sealed record EnrollmentRef(int EnrollmentId, EnrollmentStatus Status);
}
