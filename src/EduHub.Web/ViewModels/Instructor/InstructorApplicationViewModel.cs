using System.ComponentModel.DataAnnotations;
using EduHub.Data.Entities;
using EduHub.Services.InstructorVerification;

namespace EduHub.Web.ViewModels.Instructor;

public sealed class InstructorApplicationInput
{
    [StringLength(160)] public string? ProfessionalTitle { get; set; }
    [StringLength(2000)] public string? Bio { get; set; }
    [StringLength(500)] public string? Expertise { get; set; }
    [Range(0, 80)] public int YearsOfExperience { get; set; }
    [StringLength(2000)] public string? Education { get; set; }
    [StringLength(2000)] public string? ProfessionalExperience { get; set; }
    [StringLength(2000)] public string? TeachingExperience { get; set; }
    [StringLength(256)] public string? TeachingLanguages { get; set; }
    [StringLength(512)] public string? EvidenceUrl { get; set; }
    [StringLength(512)] public string? TeachingDemoUrl { get; set; }

    public InstructorQualifications ToQualifications() => new(ProfessionalTitle ?? "", Bio ?? "", Expertise ?? "",
        YearsOfExperience, Education ?? "", ProfessionalExperience ?? "", TeachingExperience ?? "",
        TeachingLanguages ?? "", EvidenceUrl ?? "", TeachingDemoUrl ?? "");

    public static InstructorApplicationInput From(InstructorApplication? a) => a is null ? new() : new()
    {
        ProfessionalTitle = a.ProfessionalTitle, Bio = a.Bio, Expertise = a.Expertise, YearsOfExperience = a.YearsOfExperience,
        Education = a.Education, ProfessionalExperience = a.ProfessionalExperience, TeachingExperience = a.TeachingExperience,
        TeachingLanguages = a.TeachingLanguages, EvidenceUrl = a.EvidenceUrl, TeachingDemoUrl = a.TeachingDemoUrl
    };
}

public sealed record InstructorApplicationPage(ApplicantWorkspace Workspace, int Step, InstructorApplicationInput Input)
{
    public int ApplicationId => Workspace.Application?.Id ?? 0;
    public string Version => Convert.ToBase64String(Workspace.Application?.RowVersion ?? []);
}
