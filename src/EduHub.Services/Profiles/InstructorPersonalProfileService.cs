using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Services.Profiles;

public sealed record InstructorPersonalProfile(string DisplayName, string Email, string? Title, string? Bio,
    string? Expertise, string? Website, string? LinkedIn, string? GitHub, bool HasAvatar, int Published, int Enrollments);
public sealed record InstructorProfileUpdate(string DisplayName, string? Title, string? Bio, string? Expertise,
    string? Website, string? LinkedIn, string? GitHub);

public sealed record InstructorSettings(string DisplayName, string Email, bool EnrollmentEmails, bool ApprovalEmails, bool PlatformEmails);

public sealed class InstructorPersonalProfileService(ApplicationDbContext db, ICurrentUser me)
{
    private int Owner => me.IsAuthenticated && me.UserId is int id ? id : throw new ForbiddenException();
    private async Task<InstructorProfile> LoadAsync(CancellationToken ct)
    {
        if (me.Role != Roles.Instructor) throw new ForbiddenException();
        var id = Owner;
        return await db.InstructorProfiles.Include(p => p.User)
            .SingleOrDefaultAsync(p => p.InstructorProfileId == id && p.ApprovalStatus == InstructorApprovalStatus.Approved && p.User.IsActive, ct)
            ?? throw new ForbiddenException();
    }
    public async Task<InstructorPersonalProfile> GetAsync(CancellationToken ct)
    {
        var p = await LoadAsync(ct);
        var id = p.InstructorProfileId;
        var published = await db.Courses.CountAsync(c => c.InstructorProfileId == id && c.Status == CourseStatus.Published, ct);
        var enrollments = await db.Enrollments.CountAsync(e => e.Course.InstructorProfileId == id &&
            (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed), ct);
        return new(p.User.DisplayName, p.User.Email ?? "", p.ProfessionalTitle, p.Bio, p.Expertise,
            p.WebsiteUrl, p.LinkedInUrl, p.GitHubUrl, await HasOwnAvatarAsync(ct), published, enrollments);
    }
    public async Task<InstructorSettings> GetSettingsAsync(CancellationToken ct)
    {
        var p = await LoadAsync(ct);
        return new(p.User.DisplayName, p.User.Email ?? "", p.EnrollmentEmails, p.ApprovalEmails, p.PlatformEmails);
    }

    public async Task SaveSettingsAsync(string displayName, bool enrollmentEmails, bool approvalEmails, bool platformEmails, CancellationToken ct)
    {
        var p = await LoadAsync(ct);
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Trim().Length > 200)
            throw new ArgumentException("Invalid display name.");
        p.User.DisplayName = displayName.Trim();
        p.User.ConcurrencyStamp = Guid.NewGuid().ToString();
        p.EnrollmentEmails = enrollmentEmails;
        p.ApprovalEmails = approvalEmails;
        p.PlatformEmails = platformEmails;
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> HasOwnAvatarAsync(CancellationToken ct = default)
    {
        var id = Owner;
        return db.Set<UserAvatar>().AsNoTracking().AnyAsync(a => a.UserId == id, ct);
    }
    public async Task<byte[]?> GetOwnAvatarAsync(CancellationToken ct)
    {
        var id = Owner;
        return await db.Set<UserAvatar>().AsNoTracking().Where(a => a.UserId == id)
            .Select(a => a.Png).SingleOrDefaultAsync(ct);
    }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public static bool ValidLink(string? value) => string.IsNullOrWhiteSpace(value) ||
        (Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
         !string.IsNullOrWhiteSpace(uri.Host) && string.IsNullOrEmpty(uri.UserInfo));
    public async Task SaveAsync(InstructorProfileUpdate input, byte[]? png, bool remove, CancellationToken ct)
    {
        var p = await LoadAsync(ct);
        if (string.IsNullOrWhiteSpace(input.DisplayName) || input.DisplayName.Trim().Length > 200 ||
            input.Title?.Length > 160 || input.Bio?.Length > 2000 || input.Expertise?.Length > 500 ||
            new[] {input.Website,input.LinkedIn,input.GitHub}.Any(v => v?.Length > 512 || !ValidLink(v)) ||
            (png is not null && (png.Length == 0 || png.Length > 2 * 1024 * 1024 || remove)))
            throw new ArgumentException("Invalid profile values.");
        p.User.DisplayName = input.DisplayName.Trim();
        p.User.ConcurrencyStamp = Guid.NewGuid().ToString();
        p.ProfessionalTitle = Clean(input.Title); p.Bio = Clean(input.Bio); p.Expertise = Clean(input.Expertise);
        p.WebsiteUrl = Clean(input.Website); p.LinkedInUrl = Clean(input.LinkedIn); p.GitHubUrl = Clean(input.GitHub);
        if (png is not null || remove)
        {
            var existing = await db.Set<UserAvatar>().FindAsync(new object[] {p.InstructorProfileId}, ct);
            if (remove) { if (existing is not null) db.Remove(existing); }
            else if (existing is null) db.Add(new UserAvatar { UserId = p.InstructorProfileId, Png = png! });
            else existing.Png = png!;
        }
        await db.SaveChangesAsync(ct);
    }
}
