using EduHub.Services.Abstractions;
using EduHub.Services.Courses;
using EduHub.Services.Exceptions;
using Microsoft.AspNetCore.Mvc;
namespace EduHub.Web.Areas.Instructor.Controllers;
public class AnalyticsController(InstructorAnalyticsService analytics, ICurrentUser me) : InstructorAreaController
{
 [HttpGet]
 [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
 public async Task<IActionResult> Index(int? courseId,string? period,CancellationToken ct)
 {
  try{return View(await analytics.GetAsync(me.UserId!.Value,courseId,period,ct));}
  catch(NotFoundException){return NotFound();}catch(ForbiddenException){return Forbid();}
 }
}
