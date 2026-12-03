using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace EduHub.Web.ViewComponents;
public sealed class LessonResourcesViewComponent(ApplicationDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int courseId, int lessonId)
    {
        ViewData["ResourceCourseId"] = courseId;
        ViewData["ResourceLessonId"] = lessonId;
        return View(await db.LessonResources.AsNoTracking().Where(x => x.LessonId == lessonId && x.Lesson.Section.CourseId == courseId).OrderBy(x => x.Id).ToListAsync(HttpContext.RequestAborted));
    }
}
