namespace GameHub.Domain.Entities;

using Microsoft.AspNetCore.Identity;

public class Account : IdentityUser<int>
{
    public int UserId { get; set; }
    public User User { get; set; } = default!;
}