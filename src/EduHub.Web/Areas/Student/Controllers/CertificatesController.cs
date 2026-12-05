using EduHub.Services.Abstractions;
using EduHub.Services.Certificates;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace EduHub.Web.Areas.Student.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CertificatesController(CertificateService certificates, ICertificatePdfRenderer renderer, ICurrentUser user,
    IConfiguration configuration) : StudentAreaController
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await certificates.CoursesAsync(user.UserId!.Value,ct));

    [HttpGet]
    public async Task<IActionResult> Details(int courseId,CancellationToken ct)
    {
        var certificate = await certificates.IssueAsync(user.UserId!.Value,courseId,ct);
        if (certificate == null) return NotFound();
        ViewData["CourseId"] = courseId;
        var path = Url.RouteUrl("VerifyCertificate", new { code = certificate.Code });
        ViewData["VerificationPath"] = path;
        if (Uri.TryCreate(configuration["Certificates:PublicBaseUrl"],UriKind.Absolute,out var origin) && origin.Scheme == "https")
        {
            var verificationUrl = origin.AbsoluteUri.TrimEnd('/') + path;
            ViewData["LinkedIn"] = QueryHelpers.AddQueryString("https://www.linkedin.com/profile/add", new Dictionary<string,string?>
            {
                ["startTask"] = "CERTIFICATION_NAME",
                ["name"] = certificate.CourseTitle,
                ["organizationName"] = "EduHub",
                ["issueYear"] = certificate.CompletedAtUtc.Year.ToString(),
                ["issueMonth"] = certificate.CompletedAtUtc.Month.ToString(),
                ["certId"] = certificate.Code,
                ["certUrl"] = verificationUrl
            });
        }
        return View(certificate);
    }

    [HttpGet]
    public async Task<IActionResult> Download(int courseId,CancellationToken ct)
    {
        var certificate = await certificates.IssueAsync(user.UserId!.Value,courseId,ct);
        return certificate == null ? NotFound() : File(renderer.Render(certificate),"application/pdf",$"EduHub-{certificate.Code}.pdf");
    }
}
