namespace GameHub.Domain.Entities;

public class User
{
    public int Id { get; set; }

    public string Nickname { get; set; } = "";

    public string? Avatar { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Account? Account { get; set; }

    public bool Disabled { get; set; } = false;
    public ICollection<UserRoleAssignment> Roles { get; set; } = [];
}
