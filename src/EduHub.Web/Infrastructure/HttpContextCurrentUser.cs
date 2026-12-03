using System.Security.Claims;
using EduHub.Services.Abstractions;

namespace EduHub.Web.Infrastructure;

public sealed class HttpContextCurrentUser : ICurrentUser
{
    private readonly ClaimsPrincipal? _principal;

    public HttpContextCurrentUser(IHttpContextAccessor accessor) => _principal = accessor.HttpContext?.User;

    public bool IsAuthenticated => _principal?.Identity?.IsAuthenticated == true;

    public int? UserId => int.TryParse(_principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string? Role => _principal?.FindFirstValue(ClaimTypes.Role);
}
