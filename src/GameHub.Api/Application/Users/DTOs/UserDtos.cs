namespace GameHub.Application.Users.Validators;

public record UpdateUserRequest(
    string? Email,
    string? Nickname
);