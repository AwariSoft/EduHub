using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EduHub.Data.Entities;

/// <summary>Normalized PNG avatar; separate from Identity user queries.</summary>
[Table("UserAvatar")]
public sealed class UserAvatar
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int UserId { get; set; }
    [Required]
    public byte[] Png { get; set; } = [];
    public ApplicationUser User { get; set; } = null!;
}
