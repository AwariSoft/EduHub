using EduHub.Services.Abstractions;
using EduHub.Services.Courses;
using EduHub.Services.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Instructor.Controllers;

public class StudentsController(InstructorStudentsService students, ICurrentUser me) : InstructorAreaController
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(int? courseId, string? q, string? dates, string? status, int page = 1,
        int? studentId = null, bool fragment = false, CancellationToken ct = default)
    {
        try {
            var model = await students.GetAsync(me.UserId!.Value, courseId, q, dates, status, page, studentId, ct);
            return fragment ? PartialView("_StudentDirectory", model) : View(model);
        }
        catch (NotFoundException) { return NotFound(); }
        catch (ForbiddenException) { return Forbid(); }
    }
}
