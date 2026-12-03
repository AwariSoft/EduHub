namespace EduHub.Data.Entities;

public sealed class PlatformSetting
{
    public const int CurrentId = 1;
    public int Id { get; set; }
    public decimal CommissionPercent { get; set; }
}
