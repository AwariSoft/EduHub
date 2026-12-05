using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace EduHub.Web.ViewModels.Instructor;

public sealed class InstructorSettingsViewModel
{
    [Required, StringLength(200), Display(Name = "Full Name")]
    public string DisplayName { get; set; } = string.Empty;
    [BindNever, ValidateNever]
    public string Email { get; set; } = string.Empty;
    public bool EnrollmentEmails { get; set; } = true;
    public bool ApprovalEmails { get; set; } = true;
    public bool PlatformEmails { get; set; }
}
