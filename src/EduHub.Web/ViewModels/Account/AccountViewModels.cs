using System.ComponentModel.DataAnnotations;

namespace EduHub.Web.ViewModels.Account;

// Only the fields listed here are bound: no Role / IsActive / Id (prevents overposting and escalation).

public class RegisterViewModel
{
    [Required, StringLength(200), Display(Name = "Full name")]
    public string DisplayName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256), Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 8), Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "Passwords do not match."), Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class LoginViewModel
{
    [Required, EmailAddress, Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class EmailViewModel
{
    [Required, EmailAddress, Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordViewModel
{
    [Required] public int UserId { get; set; }
    [Required] public string Token { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 8), Display(Name = "New password")]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "Passwords do not match."), Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ChangePasswordViewModel
{
    public bool FromInstructorSettings { get; set; }

    [Required, DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 8), Display(Name = "New password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match."), Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ProfileViewModel
{
    [Required, StringLength(200), Display(Name = "Full name")]
    public string DisplayName { get; set; } = string.Empty;

    [StringLength(2000), Display(Name = "Learning preferences")]
    public string? StudentPreferences { get; set; }

    [StringLength(2000), Display(Name = "Instructor bio")]
    public string? InstructorBio { get; set; }

    // Read-only, never bound back into the service.
    public string Email { get; set; } = string.Empty;
    public string? Role { get; set; }
    public string ApplicationStatus { get; set; } = "None";
}

public class ApplyToTeachViewModel
{
    [StringLength(2000), Display(Name = "Tell us about your teaching experience")]
    public string? Bio { get; set; }
}
