namespace EduHub.Data.Entities;

// Stored as TINYINT with a CHECK constraint (physical-model §1, §5).
public enum CourseStatus : byte
{
    Draft = 0,
    PendingApproval = 1,
    Published = 2,
    Rejected = 3,
    Unpublished = 4
}
