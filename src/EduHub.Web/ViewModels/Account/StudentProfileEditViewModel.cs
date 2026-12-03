using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace EduHub.Web.ViewModels.Account;

public sealed class StudentProfileEditViewModel
{
    [Required, StringLength(200), Display(Name = "Full name")]
    public string DisplayName { get; set; } = string.Empty;
    [StringLength(2000), Display(Name = "Learning interests")]
    public string? StudentPreferences { get; set; }
    public IFormFile? Picture { get; set; }
    public bool RemovePicture { get; set; }
    [BindNever, ValidateNever] public string Email { get; set; } = string.Empty;
    [BindNever, ValidateNever] public string SavedDisplayName { get; set; } = string.Empty;
    [BindNever, ValidateNever] public bool HasAvatar { get; set; }
}
