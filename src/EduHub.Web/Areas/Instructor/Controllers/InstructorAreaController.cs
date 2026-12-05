using EduHub.Services.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Instructor.Controllers;

[Area("Instructor")]
[Authorize(Policy = Policies.InstructorOnly)]
public abstract class InstructorAreaController : Controller { }
