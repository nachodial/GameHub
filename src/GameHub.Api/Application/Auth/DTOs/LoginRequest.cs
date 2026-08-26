namespace GameHub.Application.Auth.DTOs;

public record LoginRequest(
    string Email,
    string Password
);