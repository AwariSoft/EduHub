using Microsoft.AspNetCore.Identity;

namespace EduHub.Data.Entities;

public class ApplicationUser : IdentityUser<int>
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>BR-26: a deactivated user cannot sign in; data is kept.</summary>
    public bool IsActive { get; set; } = true;
}
