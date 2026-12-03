namespace EduHub.Data.Seed;

/// <summary>The three application roles (BR-29: one role per user).</summary>
public static class RoleNames
{
    public const string Student = "Student";
    public const string Instructor = "Instructor";
    public const string Admin = "Admin";

    public static readonly string[] All = [Student, Instructor, Admin];
}
