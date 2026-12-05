using EduHub.Services.Common;
using EduHub.Services.Qa;
using EduHub.Web.ViewModels.Shared;

namespace EduHub.Web.ViewModels.Qa;

public sealed record QaIndexViewModel(int CourseId, PagedResult<QaQuestionDto> Questions, PagerViewModel Pager);
