using Api.Enums;

public class UserRoleAssignment
{
    public int UserId { get; set; }
    public User User { get; set; } = default!;
    public UserRole Role { get; set; }
}