using EduHub.Services.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Infrastructure;

public static class RoleRedirect
{
    /// <summary>Local return URL if safe, otherwise the role's dashboard (open-redirect guard).</summary>
    public static IActionResult To(Controller c, string? returnUrl, string? role)
    {
        if (!string.IsNullOrEmpty(returnUrl) && c.Url.IsLocalUrl(returnUrl))
        {
            return c.LocalRedirect(returnUrl);
        }

        var area = role switch
        {
            Roles.Admin => "Admin",
            Roles.Instructor => "Instructor",
            _ => "Student"
        };
        return c.RedirectToAction("Index", "Dashboard", new { area });
    }
}
