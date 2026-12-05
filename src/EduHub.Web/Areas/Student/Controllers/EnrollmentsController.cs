using System.ComponentModel.DataAnnotations;
using EduHub.Services.Abstractions;
using EduHub.Services.Enrollments;
using EduHub.Services.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Student.Controllers;

public class EnrollmentsController : StudentAreaController
{
    private readonly IEnrollmentService _enrollments;
    private readonly ICurrentUser _me;

    public EnrollmentsController(IEnrollmentService enrollments, ICurrentUser me)
    {
        _enrollments = enrollments;
        _me = me;
    }

    /// <summary>Free enrolment only. The price is decided on the server; no client value is read.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int courseId, CancellationToken ct)
    {
        try
        {
            await _enrollments.EnrollFreeAsync(_me.UserId!.Value, courseId, ct);
            TempData["Success"] = "You are enrolled in this course.";
            return RedirectToAction("Course", "Learning", new { area = "Student", courseId });
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (ForbiddenException ex)
        {
            TempData["Error"] = ex.Message;
        }
        catch (ValidationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction("Index", "Qa", new { area = "Student", courseId });
    }
}
