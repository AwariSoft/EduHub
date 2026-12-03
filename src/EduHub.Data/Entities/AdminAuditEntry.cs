namespace EduHub.Data.Entities;

public sealed class AdminAuditEntry
{
    public int Id { get; set; }
    public int ActorId { get; set; }
    public string Action { get; set; } = "";
    public string Subject { get; set; } = "";
    public string? Reason { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}
