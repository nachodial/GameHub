namespace GameHub.Application.Auth.Services;

using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

public class UserRoleService
{
    private readonly AppDbContext _context;

    public UserRoleService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<UserRole>> GetRolesAsync(int userId)
    {
        return await _context.UserRoleAssignments.Where(ura => ura.UserId == userId).Select(ura => ura.Role).ToListAsync();
    }

    public void AssignRole(int userId, UserRole role)
    {
        _context.UserRoleAssignments.Add(new UserRoleAssignment { UserId = userId, Role = role });
    }
}