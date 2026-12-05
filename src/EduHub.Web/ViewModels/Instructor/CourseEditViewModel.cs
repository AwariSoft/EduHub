using System.ComponentModel.DataAnnotations;
using EduHub.Data.Entities;
using EduHub.Services.Courses;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EduHub.Web.ViewModels.Instructor;

public class CourseEditViewModel
{
    public int? CourseId { get; set; }

    /// <summary>Base64 row version from the loaded course; sent back so concurrent edits are detected.</summary>
    public byte[]? RowVersion { get; set; }

    [Required(ErrorMessage = "Title is required.")]
    [StringLength(256, ErrorMessage = "Title must be 256 characters or fewer.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Description is required.")]
    [StringLength(5000, ErrorMessage = "Description must be 5000 characters or fewer.")]
    public string Description { get; set; } = string.Empty;

    [StringLength(500)]
    public string? ShortDescription { get; set; }
    [StringLength(16)]
    public string? Language { get; set; }
    public bool DescriptionIsFormatted { get; set; }
    public IFormFile? Thumbnail { get; set; }
    public bool RemoveThumbnail { get; set; }
    public bool HasThumbnail { get; set; }
    public IEnumerable<SelectListItem> LanguageOptions => CourseLanguages.Options.Select(x => new SelectListItem(x.Name, x.Code));

    [Display(Name = "Category")]
    [Range(1, int.MaxValue, ErrorMessage = "Select a category.")]
    public int CategoryId { get; set; }

    [Display(Name = "Level")]
    public CourseLevel Level { get; set; } = CourseLevel.Beginner;

    [Range(0, 10000, ErrorMessage = "Price must be between 0 and 10000.")]
    public decimal Price { get; set; }

    public CourseStatus? Status { get; set; }

    public bool HasLearnerHistory { get; set; }
    public bool IsEditable => Status is not CourseStatus status || CourseEditingPolicy.CanEditInformation(status);

    public IEnumerable<SelectListItem> CategoryOptions { get; set; } = [];
    public IEnumerable<SelectListItem> LevelOptions => Enum.GetValues<CourseLevel>()
        .Select(l => new SelectListItem(l.ToString(), ((byte)l).ToString()));

    public static CourseEditViewModel FromDetail(CourseDetailDto d) => new()
    {
        CourseId = d.CourseId,
        RowVersion = d.RowVersion,
        Title = d.Title,
        Description = d.Description,
        ShortDescription = d.ShortDescription,
        Language = d.Language,
        DescriptionIsFormatted = d.DescriptionIsFormatted,
        HasThumbnail = d.HasThumbnail,
        CategoryId = d.CategoryId,
        Level = d.Level,
        Price = d.Price,
        Status = d.Status,
        HasLearnerHistory = d.HasLearnerHistory,
    };

    public CourseEditRequest ToRequest(string? thumbnailKey = null) => new(Title, Description, CategoryId, Level, Price,
        ShortDescription, Language, DescriptionIsFormatted, thumbnailKey, RemoveThumbnail);
}

public class InstructorDashboardViewModel
{
    public string DisplayName { get; set; } = string.Empty;
    public InstructorCourseSummaryDto Summary { get; set; } = new(0, 0, 0, 0, 0, 0);
    public InstructorEnrollmentSummaryDto EnrollmentSummary { get; set; } = new(0, 0, 0);
    public IReadOnlyList<InstructorEarningsDto> Earnings { get; set; } = [];
    public IReadOnlyList<CourseListItemDto> RecentCourses { get; set; } = [];
}

public sealed record CourseWorkflowActionsViewModel(int CourseId, CourseStatus Status, string ReturnTo, bool InEditor = false);
