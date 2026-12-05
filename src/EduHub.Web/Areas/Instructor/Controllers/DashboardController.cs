using EduHub.Services.Abstractions;
using EduHub.Services.Courses;
using EduHub.Services.Exceptions;
using EduHub.Services.Profiles;
using EduHub.Web.ViewModels.Instructor;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Instructor.Controllers;

public class DashboardController : InstructorAreaController
{
    private readonly IProfileService _profiles;
    private readonly ICourseService _courses;
    private readonly ICurrentUser _me;

    public DashboardController(IProfileService profiles, ICourseService courses, ICurrentUser me)
    {
        _profiles = profiles;
        _courses = courses;
        _me = me;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var id = _me.UserId!.Value;
        try
        {
            var profile = await _profiles.GetAsync(id, ct);
            var vm = new InstructorDashboardViewModel
            {
                DisplayName = profile.DisplayName,
                Summary = await _courses.GetSummaryAsync(id, ct),
                EnrollmentSummary = await _courses.GetEnrollmentSummaryAsync(id, ct),
                Earnings = await _courses.GetRecordedEarningsAsync(id, ct),
                RecentCourses = (await _courses.ListOwnedAsync(id, ct)).Take(4).ToList(),
            };
            return View(vm);
        }
        catch (ForbiddenException)
        {
            // Instructor role without an approved profile: deny, do not fail with a server error.
            return Forbid();
        }
    }
}
