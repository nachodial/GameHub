namespace GameHub.Application.Matches.DTOs;

using GameHub.Application.Matches.Mappers;
using GameHub.Domain.Entities;

public enum MatchError
{
    MatchNotFound,
    UserNotFound,
    GameUnavailable,
    InvalidSettings,
    InvalidPassword,
    AccessDenied,
    SeatUnavailable,
    NotEnoughPlayers,
    InvalidState
}

public sealed record MatchOperationResult(MatchResponse? Response, MatchError? Error)
{
    public static MatchOperationResult FromMatch(Match match, int userId, string? startErrorCode = null)
        => new(MatchMapper.ToResponse(match, userId) with { StartErrorCode = startErrorCode }, null);

    public static MatchOperationResult Failure(MatchError error)
        => new(null, error);
}
