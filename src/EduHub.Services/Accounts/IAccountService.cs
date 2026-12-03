namespace EduHub.Services.Accounts;

public interface IAccountService
{
    /// <summary>Creates a Student account + profile atomically and sends the confirmation email.</summary>
    Task<AccountResult> RegisterStudentAsync(RegisterRequest request, LinkBuilder confirmationLink, CancellationToken ct = default);

    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task LogoutAsync();

    Task<AccountResult> ConfirmEmailAsync(int userId, string token);

    /// <summary>Always succeeds from the caller's perspective (no account enumeration).</summary>
    Task ResendConfirmationAsync(string email, LinkBuilder confirmationLink, CancellationToken ct = default);

    /// <summary>Always succeeds from the caller's perspective (no account enumeration).</summary>
    Task ForgotPasswordAsync(string email, LinkBuilder resetLink, CancellationToken ct = default);

    Task<AccountResult> ResetPasswordAsync(int userId, string token, string newPassword);
    Task<AccountResult> ChangePasswordAsync(int userId, string currentPassword, string newPassword);

    Task<AccountResult> CloseOwnInstructorAccountAsync(string currentPassword, CancellationToken ct = default);

    Task<AccountInfo?> GetAccountAsync(int userId, CancellationToken ct = default);

    /// <summary>BR-26. Deactivated users cannot sign in and existing sessions are invalidated. Admin only.</summary>
    Task<AccountResult> SetActiveAsync(int userId, bool isActive, CancellationToken ct = default);
}
