using EduHub.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EduHub.Data.Seed;

/// <summary>
/// Idempotent seeding of roles and the optional development/bootstrap admin.
/// The admin comes only from configuration (user-secrets / env); nothing is hardcoded (PD-06).
/// </summary>
public class IdentitySeeder
{
    private readonly RoleManager<IdentityRole<int>> _roles;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IConfiguration _configuration;
    private readonly ILogger<IdentitySeeder> _logger;

    public IdentitySeeder(
        RoleManager<IdentityRole<int>> roles,
        UserManager<ApplicationUser> users,
        IConfiguration configuration,
        ILogger<IdentitySeeder> logger)
    {
        _roles = roles;
        _users = users;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        foreach (var role in RoleNames.All)
        {
            if (!await _roles.RoleExistsAsync(role))
            {
                var result = await _roles.CreateAsync(new IdentityRole<int>(role));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not create role {role}: {string.Join("; ", result.Errors.Select(e => e.Code))}");
                }
            }
        }

        await SeedAdminAsync();
    }

    private async Task SeedAdminAsync()
    {
        var email = _configuration["Seed:AdminEmail"];
        var password = _configuration["Seed:AdminPassword"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            _logger.LogWarning("Seed:AdminEmail / Seed:AdminPassword not configured; no admin account seeded.");
            return;
        }

        if (await _users.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = "Administrator",
            CreatedAtUtc = DateTime.UtcNow,
            IsActive = true
        };

        var create = await _users.CreateAsync(admin, password);
        if (!create.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not seed admin: {string.Join("; ", create.Errors.Select(e => e.Code))}");
        }

        var role = await _users.AddToRoleAsync(admin, RoleNames.Admin);
        if (!role.Succeeded)
        {
            await _users.DeleteAsync(admin);
            throw new InvalidOperationException("Could not assign Admin role to the seeded admin.");
        }

        _logger.LogInformation("Seeded admin account with id {UserId}.", admin.Id);
    }
}
