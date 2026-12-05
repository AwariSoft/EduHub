using System.ComponentModel.DataAnnotations;
using EduHub.Services.Profiles;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
namespace EduHub.Web.ViewModels.Instructor;
public sealed class InstructorPersonalProfileViewModel
{
    [Required, StringLength(200), Display(Name="Full Name")] public string DisplayName {get;set;} = "";
    [StringLength(160), Display(Name="Professional Title")] public string? Title {get;set;}
    [StringLength(2000), Display(Name="Biography")] public string? Bio {get;set;}
    [StringLength(500)] public string? Expertise {get;set;}
    [StringLength(512)] public string? Website {get;set;}
    [StringLength(512)] public string? LinkedIn {get;set;}
    [StringLength(512)] public string? GitHub {get;set;}
    public IFormFile? Picture {get;set;}
    public bool RemovePicture {get;set;}
    [BindNever, ValidateNever] public InstructorPersonalProfile? Saved {get;set;}
}
