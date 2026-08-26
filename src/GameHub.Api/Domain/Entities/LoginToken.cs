namespace GameHub.Domain.Entities;

using GameHub.Domain.Enums;

public class LoginToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = default!;
    public string TokenHash { get; set; } = "";
    public LoginTokenPurpose Purpose { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; } = null;
}