namespace EduHub.Services.Accounts;

/// <summary>Outcome of an account operation. Errors are safe to show to end users.</summary>
public sealed record AccountResult(bool Succeeded, IReadOnlyList<string> Errors)
{
    public static AccountResult Success { get; } = new(true, []);
    public static AccountResult Fail(params string[] errors) => new(false, errors);
}

public enum LoginStatus
{
    Succeeded,
    Failed,
    LockedOut,
    NotConfirmed,
    Deactivated
}

public sealed record LoginRequest(string Email, string Password, bool RememberMe);

public sealed record LoginResult(LoginStatus Status, string? Role = null);

public sealed record RegisterRequest(string DisplayName, string Email, string Password);

/// <summary>Builds an absolute link from (userId, url-safe token). Supplied by the presentation layer.</summary>
public delegate string LinkBuilder(int userId, string token);

public sealed record AccountInfo(int UserId, string DisplayName, string Email, string? Role);
