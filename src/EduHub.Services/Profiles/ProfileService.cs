using EduHub.Data;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Accounts;
using EduHub.Services.Authorization;
using EduHub.Services.Exceptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using EduHub.Services.InstructorVerification;

namespace EduHub.Services.Profiles;

public enum ApplicationStatus { None, Pending, Approved, Rejected }

public sealed record ProfileDto(int UserId, string DisplayName, string Email, string? Role,
    string? StudentPreferences, string? InstructorBio, ApplicationStatus InstructorApplication);

public sealed record UpdateProfileRequest(string DisplayName, string? StudentPreferences, string? InstructorBio);

public sealed record PendingApplicationDto(int UserId, string DisplayName, string Email, string? Bio, DateTime AppliedAtUtc);

public interface IProfileService
{
    /// <summary>Returns the profile of <paramref name="userId"/>; NotFound unless it is the caller's own.</summary>
    Task<ProfileDto> GetAsync(int userId, CancellationToken ct = default);

    Task UpdateAsync(int userId, UpdateProfileRequest request, CancellationToken ct = default);

    Task UpdateStudentAsync(int userId, string displayName, string? preferences, byte[]? png, bool removeAvatar, CancellationToken ct = default);

    /// <summary>Student applies to become an instructor (Q-07 proposed rule). Role does not change until approval.</summary>
    Task<AccountResult> ApplyToTeachAsync(string? bio, CancellationToken ct = default);

    Task<IReadOnlyList<PendingApplicationDto>> ListPendingApplicationsAsync(CancellationToken ct = default);

    /// <summary>Admin only. Swaps Student -> Instructor atomically (BR-29) and rotates the security stamp.</summary>
    Task ApproveInstructorAsync(int userId, CancellationToken ct = default);

    /// <summary>Admin only.</summary>
    Task RejectInstructorAsync(int userId, CancellationToken ct = default);
}

public class ProfileService : IProfileService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly ILogger<ProfileService> _logger;
    private readonly IOptions<InstructorApplicationOptions> _verification;

    public ProfileService(ApplicationDbContext db, UserManager<ApplicationUser> users, IUnitOfWork uow,
        ICurrentUser currentUser, IClock clock, ILogger<ProfileService> logger, IOptions<InstructorApplicationOptions> verification)
    {
        _db = db;
        _users = users;
        _uow = uow;
        _currentUser = currentUser;
        _clock = clock;
        _logger = logger;
        _verification = verification;
    }

    public async Task<ProfileDto> GetAsync(int userId, CancellationToken ct = default)
    {
        OwnershipGuard.EnsureOwner(userId, _currentUser);
        var user = await _users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException();
        var role = (await _users.GetRolesAsync(user)).FirstOrDefault();
        var student = await _db.StudentProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.StudentId == userId, ct);
        var instructor = await _db.InstructorProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.InstructorProfileId == userId, ct);

        return new ProfileDto(user.Id, user.DisplayName, user.Email ?? string.Empty, role,
            student?.Preferences, instructor?.Bio, ToStatus(instructor));
    }

    public async Task UpdateAsync(int userId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        OwnershipGuard.EnsureOwner(userId, _currentUser);
        var user = await _users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException();
        user.DisplayName = request.DisplayName.Trim();
        await _users.UpdateAsync(user);

        var student = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.StudentId == userId, ct);
        if (student is not null)
        {
            student.Preferences = Clean(request.StudentPreferences);
        }

        var instructor = await _db.InstructorProfiles.FirstOrDefaultAsync(p => p.InstructorProfileId == userId, ct);
        if (instructor is not null)
        {
            instructor.Bio = Clean(request.InstructorBio);
        }

        await _uow.SaveChangesAsync(ct);
    }

    // Use the same user and avatar tables as the existing instructor profile; no schema changes.
    public async Task UpdateStudentAsync(int userId, string displayName, string? preferences, byte[]? png, bool removeAvatar, CancellationToken ct = default)
    {
        OwnershipGuard.EnsureOwner(userId, _currentUser);
        if (_currentUser.Role != Roles.Student) throw new ForbiddenException();
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Trim().Length > 200 || preferences?.Length > 2000 ||
            (png is not null && (png.Length == 0 || png.Length > 2 * 1024 * 1024 || removeAvatar)))
            throw new ArgumentException("Invalid profile values.");
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var student = await _db.StudentProfiles.Include(p => p.User).SingleOrDefaultAsync(p => p.StudentId == userId && p.User.IsActive, ct)
            ?? throw new NotFoundException();
        student.User.DisplayName = displayName.Trim();
        student.Preferences = Clean(preferences);
        var result = await _users.UpdateAsync(student.User);
        if (!result.Succeeded) throw new ArgumentException("Profile could not be saved. Reload and try again.");
        if (png is not null || removeAvatar)
        {
            var avatar = await _db.Set<UserAvatar>().FindAsync(new object[] { userId }, ct);
            if (removeAvatar) { if (avatar is not null) _db.Remove(avatar); }
            else if (avatar is null) _db.Add(new UserAvatar { UserId = userId, Png = png! });
            else avatar.Png = png!;
        }
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<AccountResult> ApplyToTeachAsync(string? bio, CancellationToken ct = default)
    {
        if (_verification.Value.Enabled) return AccountResult.Fail("Use the instructor verification application.");
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is not int userId)
        {
            throw new ForbiddenException();
        }

        if (_currentUser.Role != Roles.Student)
        {
            return AccountResult.Fail("Only students can apply to teach.");
        }

        var existing = await _db.InstructorProfiles.FirstOrDefaultAsync(p => p.InstructorProfileId == userId, ct);
        if (existing is { ApprovalStatus: InstructorApprovalStatus.Pending })
        {
            return AccountResult.Fail("Your application is already pending review.");
        }

        if (existing is null)
        {
            _db.InstructorProfiles.Add(new InstructorProfile
            {
                InstructorProfileId = userId,
                Bio = Clean(bio),
                ApprovalStatus = InstructorApprovalStatus.Pending,
                AppliedAtUtc = _clock.UtcNow
            });
        }
        else // re-application after rejection
        {
            existing.Bio = Clean(bio);
            existing.ApprovalStatus = InstructorApprovalStatus.Pending;
            existing.AppliedAtUtc = _clock.UtcNow;
            existing.DecidedAtUtc = null;
        }

        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("User {UserId} applied to teach", userId);
        return AccountResult.Success;
    }

    public async Task<IReadOnlyList<PendingApplicationDto>> ListPendingApplicationsAsync(CancellationToken ct = default)
    {
        RequireAdmin();
        return await _db.InstructorProfiles.AsNoTracking()
            .Where(p => p.ApprovalStatus == InstructorApprovalStatus.Pending)
            .OrderBy(p => p.AppliedAtUtc)
            .Select(p => new PendingApplicationDto(p.InstructorProfileId, p.User.DisplayName, p.User.Email!, p.Bio, p.AppliedAtUtc))
            .ToListAsync(ct);
    }

    public async Task ApproveInstructorAsync(int userId, CancellationToken ct = default)
    {
        if (_verification.Value.Enabled) throw new ConflictException("Legacy instructor decisions are disabled.");
        RequireAdmin();
        await _uow.BeginTransactionAsync(ct);
        try
        {
            // Atomically claim a pending application; another decision cannot overwrite it.
            var now = _clock.UtcNow;
            var changed = await _db.InstructorProfiles
                .Where(p => p.InstructorProfileId == userId && p.ApprovalStatus == InstructorApprovalStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.ApprovalStatus, InstructorApprovalStatus.Approved)
                    .SetProperty(p => p.DecidedAtUtc, (DateTime?)now), ct);
            if (changed != 1) throw new NotFoundException();

            var user = await _users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException();
            if (!user.IsActive || !user.EmailConfirmed || !await _users.IsInRoleAsync(user, Roles.Student))
                throw new NotFoundException();
            var remove = await _users.RemoveFromRoleAsync(user, Roles.Student);
            var add = remove.Succeeded ? await _users.AddToRoleAsync(user, Roles.Instructor) : remove;
            if (!add.Succeeded) throw new InvalidOperationException("Role swap failed.");
            var stamp = await _users.UpdateSecurityStampAsync(user);
            if (!stamp.Succeeded) throw new InvalidOperationException("Security stamp rotation failed.");
            await _uow.CommitTransactionAsync(ct);
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }

        _logger.LogInformation("Admin {AdminId} approved instructor {UserId}", _currentUser.UserId, userId);
    }

    public async Task RejectInstructorAsync(int userId, CancellationToken ct = default)
    {
        if (_verification.Value.Enabled) throw new ConflictException("Legacy instructor decisions are disabled.");
        RequireAdmin();
        var now = _clock.UtcNow;
        var changed = await _db.InstructorProfiles
            .Where(p => p.InstructorProfileId == userId && p.ApprovalStatus == InstructorApprovalStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ApprovalStatus, InstructorApprovalStatus.Rejected)
                .SetProperty(p => p.DecidedAtUtc, (DateTime?)now), ct);
        if (changed != 1) throw new NotFoundException();
        _logger.LogInformation("Admin {AdminId} rejected instructor application {UserId}", _currentUser.UserId, userId);
    }

    private void RequireAdmin()
    {
        if (_currentUser.Role != Roles.Admin)
        {
            throw new ForbiddenException();
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ApplicationStatus ToStatus(InstructorProfile? p) => p?.ApprovalStatus switch
    {
        InstructorApprovalStatus.Pending => ApplicationStatus.Pending,
        InstructorApprovalStatus.Approved => ApplicationStatus.Approved,
        InstructorApprovalStatus.Rejected => ApplicationStatus.Rejected,
        _ => ApplicationStatus.None
    };
}
