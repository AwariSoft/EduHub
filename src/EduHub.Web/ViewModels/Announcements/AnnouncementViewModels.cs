using EduHub.Services.Announcements;
using EduHub.Services.Common;
using EduHub.Web.ViewModels.Shared;

namespace EduHub.Web.ViewModels.Announcements;

public sealed record AnnouncementListViewModel(int CourseId, PagedResult<AnnouncementDto> Announcements, PagerViewModel Pager);

public sealed record AnnouncementEditViewModel(int CourseId, int AnnouncementId, string Title, string Body);
