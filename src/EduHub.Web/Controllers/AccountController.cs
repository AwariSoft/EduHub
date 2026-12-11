using EduHub.Services;
using EduHub.Services.Accounts;
using EduHub.Services.Authorization;
using EduHub.Services.Email;
using Microsoft.Extensions.Options;
using EduHub.Web.Infrastructure;
using EduHub.Web.ViewModels.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EduHub.Web.Controllers;

public class AccountController : Controller
{
    private const string GenericLoginError = "Invalid email or password.";
    private readonly IAccountService _accounts;

    private readonly EmailOptions _emailOptions;

    public AccountController(IAccountService accounts, IOptions<EmailOptions> emailOptions)
    {
        _accounts = accounts;
        _emailOptions = emailOptions.Value;
    }

    // ---- Register ----
    [HttpGet, AllowAnonymous]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost, AllowAnonymous, EnableRateLimiting(DependencyInjection.AuthRateLimitPolicy)]
    public async Task<IActionResult> Register(RegisterViewModel vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(vm);

        var result = await _accounts.RegisterStudentAsync(
            new RegisterRequest(vm.DisplayName, vm.Email, vm.Password), ConfirmLink, ct);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e);
            return View(vm);
        }

        return RedirectToAction(nameof(CheckEmail));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult CheckEmail() => View();

    // ---- Login / Logout ----
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, EnableRateLimiting(DependencyInjection.AuthRateLimitPolicy)]
    public async Task<IActionResult> Login(LoginViewModel vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(vm);

        var result = await _accounts.LoginAsync(new LoginRequest(vm.Email, vm.Password, vm.RememberMe), ct);
        switch (result.Status)
        {
            case LoginStatus.Succeeded:
                return RoleRedirect.To(this, vm.ReturnUrl, result.Role);
            case LoginStatus.LockedOut:
                return View("Lockout");
            case LoginStatus.NotConfirmed:
                ViewData["NeedsConfirmation"] = true;
                ModelState.AddModelError(string.Empty, "Please confirm your email address before signing in.");
                return View(vm);
            case LoginStatus.Deactivated:
                ModelState.AddModelError(string.Empty, "This account has been deactivated. Contact support.");
                return View(vm);
            default:
                ModelState.AddModelError(string.Empty, GenericLoginError);
                return View(vm);
        }
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        await _accounts.LogoutAsync();
        return RedirectToAction("Index", "Home");
    }

    // ---- Email confirmation ----
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail(int userId, string token)
    {
        var result = await _accounts.ConfirmEmailAsync(userId, token ?? string.Empty);
        return View(result.Succeeded);
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ResendConfirmation() => View(new EmailViewModel());

    [HttpPost, AllowAnonymous, EnableRateLimiting(DependencyInjection.AuthRateLimitPolicy)]
    public async Task<IActionResult> ResendConfirmation(EmailViewModel vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(vm);
        await _accounts.ResendConfirmationAsync(vm.Email, ConfirmLink, ct);
        return RedirectToAction(nameof(CheckEmail));
    }

    // ---- Password recovery ----
    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPassword() => View(new EmailViewModel());

    [HttpPost, AllowAnonymous, EnableRateLimiting(DependencyInjection.AuthRateLimitPolicy)]
    public async Task<IActionResult> ForgotPassword(EmailViewModel vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(vm);
        await _accounts.ForgotPasswordAsync(vm.Email, ResetLink, ct);
        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPasswordConfirmation() => View();

    [HttpGet, AllowAnonymous]
    public IActionResult ResetPassword(int userId, string token) =>
        View(new ResetPasswordViewModel { UserId = userId, Token = token ?? string.Empty });

    [HttpPost, AllowAnonymous, EnableRateLimiting(DependencyInjection.AuthRateLimitPolicy)]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var result = await _accounts.ResetPasswordAsync(vm.UserId, vm.Token, vm.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e);
            return View(vm);
        }

        return RedirectToAction(nameof(ResetPasswordConfirmation));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ResetPasswordConfirmation() => View();

    // ---- Change password (authenticated) ----
    [HttpGet, Authorize]
    public async Task<IActionResult> ChangePassword([FromServices] IAuthorizationService authorization, bool fromInstructorSettings = false) => View(new ChangePasswordViewModel
    { FromInstructorSettings = fromInstructorSettings && (await authorization.AuthorizeAsync(User, HttpContext, Policies.InstructorOnly)).Succeeded });

    [HttpPost, Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel vm, [FromServices] EduHub.Services.Abstractions.ICurrentUser me, [FromServices] IAuthorizationService authorization)
    {
        var approvedInstructor = User.IsInRole(Roles.Instructor) &&
            (await authorization.AuthorizeAsync(User, HttpContext, Policies.InstructorOnly)).Succeeded;
        vm.FromInstructorSettings = vm.FromInstructorSettings && approvedInstructor;
        if (!ModelState.IsValid) return View(vm);

        var result = await _accounts.ChangePasswordAsync(me.UserId!.Value, vm.CurrentPassword, vm.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e);
            return View(vm);
        }

        TempData["Success"] = "Your password has been changed.";
        if (vm.FromInstructorSettings)
            return RedirectToAction("Index", "Settings", new { area = "Instructor" });
        if (User.IsInRole(Roles.Instructor) && !approvedInstructor)
            return RedirectToAction("Index", "Home");
        return RedirectToAction("Index", "Profile");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private string ConfirmLink(int userId, string token) =>
        AccountEmailLink(nameof(ConfirmEmail), userId, token);

    private string ResetLink(int userId, string token) =>
        AccountEmailLink(nameof(ResetPassword), userId, token);

    private string AccountEmailLink(string action, int userId, string token)
    {
        var configured = _emailOptions.PublicBaseUrl;
        if (string.IsNullOrWhiteSpace(configured))
            return Url.Action(action, "Account", new { userId, token }, Request.Scheme)!;

        if (!Uri.TryCreate(configured, UriKind.Absolute, out var origin) ||
            origin.Scheme != Uri.UriSchemeHttps || origin.IsLoopback ||
            !string.IsNullOrEmpty(origin.UserInfo) || origin.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(origin.Query) || !string.IsNullOrEmpty(origin.Fragment))
            throw new InvalidOperationException("Email:PublicBaseUrl must be a public HTTPS origin without a path, query or fragment.");

        var path = Url.Action(action, "Account", new { userId, token })
            ?? throw new InvalidOperationException("Could not generate account email route.");
        return new Uri(origin, path).AbsoluteUri;
    }
}
