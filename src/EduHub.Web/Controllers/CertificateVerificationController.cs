using EduHub.Services.Certificates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Web.Controllers;

[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CertificateVerificationController(CertificateService certificates) : Controller
{
    [HttpGet("/certificates/verify", Name = "VerifyCertificate")]
    public async Task<IActionResult> Index(string? code, CancellationToken ct)
    {
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        ViewData["Submitted"] = code != null;
        return View(await certificates.VerifyAsync(code,ct));
    }
}
