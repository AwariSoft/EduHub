using EduHub.Services.Abstractions;
using EduHub.Services.Authorization;
using EduHub.Services.Profiles;
using EduHub.Services.Learning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Areas.Student.Controllers;

[Area("Student")]
[Authorize(Policy = Policies.StudentOnly)]
public abstract class StudentAreaController : Controller { }

public class DashboardController : StudentAreaController
{
    private readonly IProfileService _profiles;
    private readonly ICurrentUser _me;

    public DashboardController(IProfileService profiles, ICurrentUser me)
    {
        _profiles = profiles;
        _me = me;
    }

    public async Task<IActionResult> Index([FromServices] StudentLearningService learning, [FromServices] EduHub.Services.Certificates.CertificateService certificates, [FromServices] EduHub.Services.Catalog.IPublicCatalogService catalog, CancellationToken ct)
    {
        var studentId = _me.UserId!.Value;
        var library = await learning.LibraryAsync(studentId, ct);
        ViewData["Learning"] = library;
        ViewData["Certificates"] = await certificates.CoursesAsync(studentId, ct);
        var discovery = await catalog.BrowseAsync(new(), ct);
        ViewData["Discovery"] = discovery;
        return View(await _profiles.GetAsync(studentId,ct));
    }
}
