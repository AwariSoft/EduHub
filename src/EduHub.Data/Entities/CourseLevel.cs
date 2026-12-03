namespace EduHub.Data.Entities;

// Stored as TINYINT with a CHECK constraint (Level IN (0,1,2)).
public enum CourseLevel : byte
{
    Beginner = 0,
    Intermediate = 1,
    Advanced = 2
}
