namespace EduHub.Data.Entities;

/// <summary>Values follow logical-model NotificationType (0..6). Written by notification observers and transactional approval workflows.</summary>
public enum NotificationType : byte
{
    Enrollment = 0,
    LessonCompleted = 1,
    CourseCompleted = 2,
    CertificateIssued = 3,
    Approval = 4,
    QaAnswer = 5,
    Announcement = 6
}

public class Notification
{
    public int NotificationId { get; set; }
    public int UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? LinkUrl { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}
