using EduHub.Data.Seed;
using EduHub.Services.Abstractions;
using EduHub.Services.Exceptions;

namespace EduHub.Services.Authorization;

public static class Roles
{
    public const string Student = RoleNames.Student;
    public const string Instructor = RoleNames.Instructor;
    public const string Admin = RoleNames.Admin;
}

/// <remarks>
/// The Instructor role is granted only when an admin approves an application, so
/// <see cref="InstructorOnly"/> already means "approved instructor".
/// </remarks>
public static class Policies
{
    public const string StudentOnly = nameof(StudentOnly);
    public const string InstructorOnly = nameof(InstructorOnly);
    public const string AdminOnly = nameof(AdminOnly);
}

/// <summary>Resource-level checks (second level of authorization, architecture §3).</summary>
public static class OwnershipGuard
{
    /// <summary>Throws <see cref="NotFoundException"/> unless the caller owns the resource.</summary>
    public static void EnsureOwner(int ownerId, ICurrentUser caller)
    {
        if (!caller.IsAuthenticated || caller.UserId != ownerId)
        {
            throw new NotFoundException();
        }
    }
}
