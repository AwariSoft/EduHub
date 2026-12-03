using EduHub.Services.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace EduHub.Web.Controllers;
[Authorize]
public sealed class AvatarController(InstructorPersonalProfileService profiles) : Controller
{
    [HttpGet, ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var bytes=await profiles.GetOwnAvatarAsync(ct);
        if (bytes is null) return NotFound();
        Response.Headers["X-Content-Type-Options"]="nosniff";
        return File(bytes,"image/png");
    }
}
