using EduHub.Services.Paths;
using Microsoft.AspNetCore.Mvc;
namespace EduHub.Web.ViewComponents;
public sealed class LandingLearningPathsViewComponent(LearningPathService paths) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() => View((await paths.BrowseAsync(null,ct:HttpContext.RequestAborted)).Paths.Take(3).ToList());
}
