using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Common;
using EduHub.Services.Courses;
using EduHub.Services.Enrollments;
using EduHub.Services.Events;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Announcements;

public sealed record AnnouncementDto(int AnnouncementId, string Title, string Body, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

public interface IAnnouncementService
{
    Task<PagedResult<AnnouncementDto>> ListForInstructorAsync(int instructorId, int courseId, int page, int pageSize, CancellationToken ct = default);
    Task<PagedResult<AnnouncementDto>> ListForStudentAsync(int studentId, int courseId, int page, int pageSize, CancellationToken ct = default);
    Task<AnnouncementDto> GetOwnedAsync(int instructorId, int announcementId, CancellationToken ct = default);
    Task<int> CreateAsync(int instructorId, int courseId, string title, string body, CancellationToken ct = default);
    Task UpdateAsync(int instructorId, int announcementId, string title, string body, CancellationToken ct = default);
    Task DeleteAsync(int instructorId, int announcementId, CancellationToken ct = default);
}

public class AnnouncementService : IAnnouncementService
{
    private const int MaxTitle = 256;
    private const int MaxBody = 5000;

    private readonly ApplicationDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly ICourseService _courses;
    private readonly IEnrollmentService _enrollments;
    private readonly IClock _clock;
    private readonly IEventPublisher _events;

    public AnnouncementService(ApplicationDbContext db, IUnitOfWork uow, ICourseService courses,
        IEnrollmentService enrollments, IClock clock, IEventPublisher events)
    {
        _db = db;
        _uow = uow;
        _courses = courses;
        _enrollments = enrollments;
        _clock = clock;
        _events = events;
    }

    public async Task<PagedResult<AnnouncementDto>> ListForInstructorAsync(int instructorId, int courseId, int page, int pageSize, CancellationToken ct = default)
    {
        await _courses.GetOwnedAsync(instructorId, courseId, ct);
        return await PageAsync(courseId, page, pageSize, ct);
    }

    public async Task<PagedResult<AnnouncementDto>> ListForStudentAsync(int studentId, int courseId, int page, int pageSize, CancellationToken ct = default)
    {
        var status = await _db.Courses.AsNoTracking()
            .Where(c => c.CourseId == courseId)
            .Select(c => (CourseStatus?)c.Status)
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException();
        if (status != CourseStatus.Published)
            throw new NotFoundException();
        if (!await _enrollments.IsEnrolledAsync(studentId, courseId, ct))
            throw new ForbiddenException("Enrol in this course to view its announcements.");

        return await PageAsync(courseId, page, pageSize, ct);
    }

    public async Task<AnnouncementDto> GetOwnedAsync(int instructorId, int announcementId, CancellationToken ct = default)
    {
        var announcement = await LoadOwnedAsync(instructorId, announcementId, track: false, ct);
        return ToDto(announcement);
    }

    public async Task<int> CreateAsync(int instructorId, int courseId, string title, string body, CancellationToken ct = default)
    {
        var course = await _courses.GetOwnedAsync(instructorId, courseId, ct);
        var now = _clock.UtcNow;
        var announcement = new Announcement
        {
            CourseId = courseId,
            Title = TextRules.Require(title, MaxTitle, "Announcement title"),
            Body = TextRules.Require(body, MaxBody, "Announcement body"),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        _db.Announcements.Add(announcement);
        await _uow.SaveChangesAsync(ct);

        // Fires on create only; edits do not re-notify students.
        await _events.PublishAsync(new AnnouncementPublished(announcement.AnnouncementId, courseId, course.Title,
            announcement.Title, now), ct);
        return announcement.AnnouncementId;
    }

    public async Task UpdateAsync(int instructorId, int announcementId, string title, string body, CancellationToken ct = default)
    {
        var announcement = await LoadOwnedAsync(instructorId, announcementId, track: true, ct);
        announcement.Title = TextRules.Require(title, MaxTitle, "Announcement title");
        announcement.Body = TextRules.Require(body, MaxBody, "Announcement body");
        announcement.UpdatedAtUtc = _clock.UtcNow;
        await _uow.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int instructorId, int announcementId, CancellationToken ct = default)
    {
        var announcement = await LoadOwnedAsync(instructorId, announcementId, track: true, ct);
        _db.Announcements.Remove(announcement);
        await _uow.SaveChangesAsync(ct);
    }

    private async Task<Announcement> LoadOwnedAsync(int instructorId, int announcementId, bool track, CancellationToken ct)
    {
        var query = _db.Announcements.Where(a => a.AnnouncementId == announcementId);
        if (!track)
            query = query.AsNoTracking();
        var announcement = await query.FirstOrDefaultAsync(ct) ?? throw new NotFoundException();

        // Ownership is enforced by the course service; a foreign course returns NotFound.
        await _courses.GetOwnedAsync(instructorId, announcement.CourseId, ct);
        return announcement;
    }

    private async Task<PagedResult<AnnouncementDto>> PageAsync(int courseId, int page, int pageSize, CancellationToken ct)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);
        var query = _db.Announcements.AsNoTracking().Where(a => a.CourseId == courseId);
        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(a => a.CreatedAtUtc).ThenByDescending(a => a.AnnouncementId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<AnnouncementDto>(rows.Select(ToDto).ToList(), page, pageSize, total);
    }

    private static AnnouncementDto ToDto(Announcement a) =>
        new(a.AnnouncementId, a.Title, a.Body, a.CreatedAtUtc, a.UpdatedAtUtc);
}
