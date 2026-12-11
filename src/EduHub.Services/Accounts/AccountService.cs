using System.Text;
using EduHub.Data;
using Microsoft.EntityFrameworkCore;
using EduHub.Data.Entities;
using EduHub.Data.Repositories;
using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Services.Email;
using EduHub.Services.Exceptions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;

namespace EduHub.Services.Accounts;

public class AccountService : IAccountService
{
    private const string GenericTokenError = "This link is invalid or has expired.";

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly IUnitOfWork _uow;
    private readonly IRepository<StudentProfile> _studentProfiles;
    private readonly IEmailSender _email;
    private readonly IClock _clock;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<AccountService> _logger;

    public AccountService(
        UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn,
        IUnitOfWork uow,
        IRepository<StudentProfile> studentProfiles,
        IEmailSender email,
        IClock clock,
        ICurrentUser currentUser,
        ILogger<AccountService> logger, ApplicationDbContext db)
    {
        _db = db;
        _users = users;
        _signIn = signIn;
        _uow = uow;
        _studentProfiles = studentProfiles;
        _email = email;
        _clock = clock;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<AccountResult> RegisterStudentAsync(
        RegisterRequest request, LinkBuilder confirmationLink, CancellationToken ct = default)
    {
        var email = request.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = request.DisplayName.Trim(),
            CreatedAtUtc = _clock.UtcNow,
            IsActive = true
        };

        // Account, role and profile are one unit: never leave a role-less user behind.
        await _uow.BeginTransactionAsync(ct);
        try
        {
            var create = await _users.CreateAsync(user, request.Password);
            if (!create.Succeeded)
            {
                await _uow.RollbackTransactionAsync(ct);
                return AccountResult.Fail(MapErrors(create));
            }

            var role = await _users.AddToRoleAsync(user, Roles.Student);
            if (!role.Succeeded)
            {
                await _uow.RollbackTransactionAsync(ct);
                _logger.LogError("Registration rolled back: role assignment failed ({Codes})",
                    string.Join(",", role.Errors.Select(e => e.Code)));
                return AccountResult.Fail("We could not create your account. Please try again.");
            }

            await _studentProfiles.AddAsync(new StudentProfile { StudentId = user.Id }, ct);
            await _uow.CommitTransactionAsync(ct);
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }

        _logger.LogInformation("User {UserId} registered", user.Id);
        await TrySendConfirmationAsync(user, confirmationLink, ct);
        return AccountResult.Success;
    }

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await _users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            return new LoginResult(LoginStatus.Failed);
        }

        if (await _users.IsLockedOutAsync(user))
        {
            return new LoginResult(LoginStatus.LockedOut);
        }

        // Verify the password first so unconfirmed/deactivated state is only revealed to the real owner.
        if (!await _users.CheckPasswordAsync(user, request.Password))
        {
            await _users.AccessFailedAsync(user);
            return new LoginResult(await _users.IsLockedOutAsync(user) ? LoginStatus.LockedOut : LoginStatus.Failed);
        }

        await _users.ResetAccessFailedCountAsync(user);

        if (!user.IsActive)
        {
            return new LoginResult(LoginStatus.Deactivated);
        }

        if (!await _users.IsEmailConfirmedAsync(user))
        {
            return new LoginResult(LoginStatus.NotConfirmed);
        }

        var props = new AuthenticationProperties { IsPersistent = request.RememberMe };
        if (!request.RememberMe)
        {
            props.ExpiresUtc = _clock.UtcNow.AddHours(8);
        }

        await _signIn.SignInAsync(user, props);
        var role = (await _users.GetRolesAsync(user)).FirstOrDefault();
        _logger.LogInformation("User {UserId} signed in", user.Id);
        return new LoginResult(LoginStatus.Succeeded, role);
    }

    public Task LogoutAsync() => _signIn.SignOutAsync();

    public async Task<AccountResult> ConfirmEmailAsync(int userId, string token)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null || !TryDecode(token, out var raw))
        {
            return AccountResult.Fail(GenericTokenError);
        }

        var result = await _users.ConfirmEmailAsync(user, raw);
        return result.Succeeded ? AccountResult.Success : AccountResult.Fail(GenericTokenError);
    }

    public async Task ResendConfirmationAsync(string email, LinkBuilder confirmationLink, CancellationToken ct = default)
    {
        var user = await _users.FindByEmailAsync(email.Trim());
        if (user is { IsActive: true, EmailConfirmed: false })
        {
            await TrySendConfirmationAsync(user, confirmationLink, ct);
        }
    }

    public async Task ForgotPasswordAsync(string email, LinkBuilder resetLink, CancellationToken ct = default)
    {
        var user = await _users.FindByEmailAsync(email.Trim());
        if (user is null || !user.IsActive || !await _users.IsEmailConfirmedAsync(user))
        {
            return;
        }

        var token = Encode(await _users.GeneratePasswordResetTokenAsync(user));
        try
        {
            await _email.SendAsync(Templates.Reset(user.Email!, user.DisplayName, resetLink(user.Id, token)), ct);
        }
        catch (Exception ex)
        {
            // Failure must look identical to success (no enumeration).
            _logger.LogError(ex, "Password reset email failed for user {UserId}", user.Id);
        }
    }

    public async Task<AccountResult> ResetPasswordAsync(int userId, string token, string newPassword)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null || !TryDecode(token, out var raw))
        {
            return AccountResult.Fail(GenericTokenError);
        }

        var result = await _users.ResetPasswordAsync(user, raw, newPassword);
        if (result.Succeeded)
        {
            _logger.LogInformation("User {UserId} reset their password", user.Id);
            return AccountResult.Success;
        }

        // Password-policy problems are actionable; everything else is a bad/expired token.
        var policy = result.Errors.Where(e => e.Code.StartsWith("Password", StringComparison.Ordinal)).ToArray();
        return policy.Length > 0
            ? AccountResult.Fail(policy.Select(e => e.Description).ToArray())
            : AccountResult.Fail(GenericTokenError);
    }

    public async Task<AccountResult> ChangePasswordAsync(int userId, string currentPassword, string newPassword)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            throw new NotFoundException();
        }

        var result = await _users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            return AccountResult.Fail(MapErrors(result));
        }

        await _signIn.RefreshSignInAsync(user);
        return AccountResult.Success;
    }

    public async Task<AccountResult> CloseOwnInstructorAccountAsync(string currentPassword, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Role != Roles.Instructor || _currentUser.UserId is not int id)
            throw new ForbiddenException();
        var user = await _users.FindByIdAsync(id.ToString());
        if (user is null || !user.IsActive || !(await _users.CheckPasswordAsync(user, currentPassword)))
            return AccountResult.Fail("Current password is incorrect or the account is unavailable.");
        if ((await _users.GetRolesAsync(user)).Any(role => role != Roles.Instructor))
            return AccountResult.Fail("Contact support to close an account with multiple roles.");
        // Preserve teaching, access and financial records. Only uncomplicated accounts may self-close.
        var stamp = Guid.NewGuid().ToString();
        var concurrency = Guid.NewGuid().ToString();
        var changed = await _db.ApplicationUsers.Where(u => u.Id == id && u.IsActive && u.ConcurrencyStamp == user.ConcurrencyStamp &&
            _db.InstructorProfiles.Any(p => p.InstructorProfileId == id && p.ApprovalStatus == InstructorApprovalStatus.Approved) &&
            !_db.Courses.IgnoreQueryFilters().Any(c => c.InstructorProfileId == id) &&
            !_db.OrderItems.IgnoreQueryFilters().Any(i => i.InstructorProfileId == id) &&
            !_db.Orders.IgnoreQueryFilters().Any(o => o.StudentId == id) &&
            !_db.Enrollments.IgnoreQueryFilters().Any(e => e.StudentId == id))
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.IsActive, false)
                .SetProperty(u => u.SecurityStamp, stamp).SetProperty(u => u.ConcurrencyStamp, concurrency), ct);
        if (changed != 1) return AccountResult.Fail("This account has teaching, purchase or enrollment records, or has changed. Contact support for managed closure.");
        await _signIn.SignOutAsync();
        _logger.LogInformation("Instructor {UserId} closed own account; records retained", id);
        return AccountResult.Success;
    }

    public async Task<AccountInfo?> GetAccountAsync(int userId, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return null;
        }

        var role = (await _users.GetRolesAsync(user)).FirstOrDefault();
        return new AccountInfo(user.Id, user.DisplayName, user.Email ?? string.Empty, role);
    }

    public async Task<AccountResult> SetActiveAsync(int userId, bool isActive, CancellationToken ct = default)
    {
        if (_currentUser.Role != Roles.Admin)
        {
            throw new ForbiddenException();
        }

        var user = await _users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException();
        user.IsActive = isActive;
        var result = await _users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            return AccountResult.Fail(MapErrors(result));
        }

        // Rotating the stamp invalidates existing sessions on their next validation.
        await _users.UpdateSecurityStampAsync(user);
        _logger.LogInformation("User {UserId} active={IsActive} set by {AdminId}", userId, isActive, _currentUser.UserId);
        return AccountResult.Success;
    }

    private async Task TrySendConfirmationAsync(ApplicationUser user, LinkBuilder link, CancellationToken ct)
    {
        try
        {
            var token = Encode(await _users.GenerateEmailConfirmationTokenAsync(user));
            await _email.SendAsync(Templates.Confirm(user.Email!, user.DisplayName, link(user.Id, token)), ct);
        }
        catch (Exception ex)
        {
            // The account exists; the user can request another email.
            _logger.LogError(ex, "Confirmation email failed for user {UserId}", user.Id);
        }
    }

    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static bool TryDecode(string token, out string raw)
    {
        try
        {
            raw = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
            return true;
        }
        catch (FormatException)
        {
            raw = string.Empty;
            return false;
        }
    }

    private static string[] MapErrors(IdentityResult result) =>
        result.Errors.Select(e => e.Code switch
        {
            "DuplicateEmail" or "DuplicateUserName" => "An account with this email already exists.",
            "InvalidEmail" or "InvalidUserName" => "Enter a valid email address.",
            "PasswordMismatch" => "The current password is incorrect.",
            var c when c.StartsWith("Password", StringComparison.Ordinal) => e.Description,
            _ => "The request could not be completed."
        }).Distinct().ToArray();
}

internal static class Templates
{
    public static EmailMessage Confirm(string to, string name, string link) => Build(
        to, name, link, "Confirm your EduHub account", "Verify your email address",
        "Welcome to EduHub. Confirm your email address to activate your account.",
        "Confirm email", "This link expires in 3 days. If you did not sign up, ignore this email.");

    public static EmailMessage Reset(string to, string name, string link) => Build(
        to, name, link, "Reset your EduHub password", "Reset your password",
        "We received a request to reset your EduHub password. Use the link below to choose a new password.",
        "Reset password", "This link expires in 1 hour. If you did not request this, ignore this email.");

    internal static EmailMessage Build(string to, string name, string? link, string subject,
        string heading, string introduction, string action, string notice, bool allowMissingLink = false)
    {
        if (link is null && !allowMissingLink) throw new InvalidOperationException("Missing account email action URL.");
        if (link is not null && (!Uri.TryCreate(link, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && !(uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp)) ||
            !string.IsNullOrEmpty(uri.UserInfo)))
            throw new InvalidOperationException("Invalid account email action URL.");

        string H(string value) => System.Net.WebUtility.HtmlEncode(value);
        var actionHtml = link is null ? $"<p>{H(action)}</p>" :
            $"<p style=\"margin:24px 0;\"><a href=\"{H(link)}\" style=\"display:inline-block;background:#2563eb;color:#ffffff;text-decoration:none;font-weight:bold;padding:12px 22px;border-radius:6px;\">{H(action)}</a></p>";
        var actionText = link is null ? action : $"{action}: {link}";
        var html = $"""
            <!doctype html>
            <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"></head>
            <body style="margin:0;background:#f1f5f9;font-family:Arial,sans-serif;color:#0f172a;">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f1f5f9;"><tr><td align="center" style="padding:24px 12px;">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;background:#ffffff;border:1px solid #e2e8f0;border-radius:12px;">
            <tr><td style="padding:28px;font-size:24px;font-weight:bold;border-bottom:1px solid #e2e8f0;">Edu<span style="color:#2563eb;">Hub</span></td></tr>
            <tr><td style="padding:28px;font-size:16px;line-height:1.6;">
            <h1 style="font-size:24px;line-height:1.3;margin:0 0 20px;">{H(heading)}</h1>
            <p>Hello {H(name)},</p><p>{H(introduction)}</p>
            {actionHtml}
            <p style="font-size:14px;color:#475569;">{H(notice)}</p>
            <p>Best regards,<br>The EduHub Team</p>
            </td></tr><tr><td style="padding:20px 28px;border-top:1px solid #e2e8f0;font-size:13px;color:#475569;">EduHub &middot; Learn Today. Build Tomorrow.</td></tr>
            </table></td></tr></table></body></html>
            """;
        return new EmailMessage(to, subject, html)
        {
            TextBody = $"Hello {name},\n\n{introduction}\n\n{actionText}\n\n{notice}\n\nBest regards,\nThe EduHub Team\nLearn Today. Build Tomorrow."
        };
    }
}
