using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EduHub.Data.Entities;
using EduHub.Data.Seed;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EduHub.Tests.Integration.Auth;

public sealed class AuthRecoveryViewTests : IClassFixture<EduHubWebFactory>
{
    private readonly EduHubWebFactory _factory;
    public AuthRecoveryViewTests(EduHubWebFactory factory) => _factory = factory;
    private HttpClient Client() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
    });

    [Theory]
    [InlineData("/Account/Login", "Welcome back.", "eh-auth-split")]
    [InlineData("/Account/Register", "Make your next move.", "eh-auth-split")]
    [InlineData("/Account/ForgotPassword", "Forgot your password?", "eh-auth-centered")]
    [InlineData("/Account/ResendConfirmation", "Resend confirmation", "eh-auth-centered")]
    [InlineData("/Account/ResetPassword?userId=1&token=invalid", "Set New Password", "eh-auth-centered")]
    public async Task Form_views_render_recovered_layout_and_antiforgery(string path, string title, string layout)
    {
        using var client = Client();
        var html = await client.GetStringAsync(path);
        Assert.Contains(title, html);
        Assert.Contains(layout, html);
        Assert.Contains("eduhub-auth.css", html);
        Assert.Contains("auth-recovery.js", html);
        Assert.Contains("name=\"__RequestVerificationToken\"", html);
        Assert.Contains("id=\"main\"", html);
    }

    [Theory]
    [InlineData("/Account/CheckEmail", "Verify your email")]
    [InlineData("/Account/ForgotPasswordConfirmation", "Check your email")]
    [InlineData("/Account/ResetPasswordConfirmation", "Password reset successfully")]
    [InlineData("/Account/AccessDenied", "Access denied")]
    [InlineData("/Account/ConfirmEmail?userId=0&token=invalid", "Link invalid or expired")]
    public async Task Status_views_render_centered_layout(string path, string title)
    {
        using var client = Client();
        var html = await client.GetStringAsync(path);
        Assert.Contains(title, html);
        Assert.Contains("eh-auth-centered", html);
    }

    [Fact]
    public async Task Registration_preserves_password_confirmation_and_no_role_assignment()
    {
        using var client = Client();
        var html = await client.GetStringAsync("/Account/Register");
        Assert.Contains("name=\"ConfirmPassword\"", html);
        Assert.DoesNotContain("name=\"Role\"", html);
        Assert.Contains("Social sign-in is not configured yet.", html);
    }

    [Fact]
    public async Task Change_password_requires_authentication()
    {
        using var client = Client();
        using var response = await client.GetAsync("/Account/ChangePassword");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.ToString() ?? string.Empty);
    }
    [Fact]
    public async Task Confirmed_account_shows_onboarding_without_automatic_signin_or_role_grant()
    {
        var email = $"r04-{Guid.NewGuid():N}@eduhub.test";
        var id = await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: false);
        var token = await _factory.QueryAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(id.ToString()) ?? throw new InvalidOperationException("Test user missing");
            return WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GenerateEmailConfirmationTokenAsync(user)));
        });
        using var client = Client();
        var html = await client.GetStringAsync($"/Account/ConfirmEmail?userId={id}&token={Uri.EscapeDataString(token)}");
        Assert.Contains("Account Successfully Verified!", html);
        Assert.Contains("/Profile/ApplyToTeach", html);
        var state = await _factory.GetStateAsync(email);
        Assert.True(state.EmailConfirmed);
        Assert.Equal(new[] { RoleNames.Student }, state.Roles);
        using var protectedPage = await client.GetAsync("/Student/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, protectedPage.StatusCode);
        Assert.Contains("/Account/Login", protectedPage.Headers.Location?.ToString() ?? string.Empty);
    }

    [Fact]
    public async Task Reset_form_preserves_token_and_changes_password_only_after_valid_submission()
    {
        var email = $"r04-{Guid.NewGuid():N}@eduhub.test";
        var id = await _factory.CreateUserAsync(email, RoleNames.Student, confirmed: true);
        var token = await _factory.QueryAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(id.ToString()) ?? throw new InvalidOperationException("Test user missing");
            return WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GeneratePasswordResetTokenAsync(user)));
        });
        using var client = Client();
        var html = await client.GetStringAsync($"/Account/ResetPassword?userId={id}&token={Uri.EscapeDataString(token)}");
        Assert.Contains("name=\"UserId\"", html);
        Assert.Contains("name=\"Token\"", html);
        var anti = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"|value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
        Assert.True(anti.Success, "Antiforgery input missing from reset form");
        var csrf = anti.Groups[1].Success ? anti.Groups[1].Value : anti.Groups[2].Value;
        var password = $"R04-{Guid.NewGuid():N}!9";
        using var response = await client.PostAsync("/Account/ResetPassword", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["UserId"] = id.ToString(), ["Token"] = token, ["Password"] = password,
            ["ConfirmPassword"] = password, ["__RequestVerificationToken"] = csrf
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("ResetPasswordConfirmation", response.Headers.Location?.ToString() ?? string.Empty);
        var changed = await _factory.QueryAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(id.ToString()) ?? throw new InvalidOperationException("Test user missing");
            return await users.CheckPasswordAsync(user, password) && !await users.CheckPasswordAsync(user, EduHubWebFactory.TestPassword);
        });
        Assert.True(changed);
    }
}
