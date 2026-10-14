using GameHub.Domain.Entities;

namespace GameHub.Application.Auth.DTOs;

public record AuthResponse(
    string Token,
    UserDto User
);

public record UserDto(
    int Id,
    string? Email,
    string Nickname,
    string? Avatar,
    List<string> Roles
);