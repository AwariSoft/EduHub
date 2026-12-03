using EduHub.Services.Common;

namespace EduHub.Web.ViewModels.Shared;

/// <summary>Drives the _Pager partial. Links target the current controller, so the same partial serves every list.</summary>
public sealed record PagerViewModel(string Action, int CourseId, int Page, int TotalPages, bool HasPrevious, bool HasNext)
{
    public static PagerViewModel From<T>(PagedResult<T> result, string action, int courseId) =>
        new(action, courseId, result.Page, result.TotalPages, result.HasPrevious, result.HasNext);
}
