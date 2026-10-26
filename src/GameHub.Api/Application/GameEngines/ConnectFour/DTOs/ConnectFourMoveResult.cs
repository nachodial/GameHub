namespace GameHub.Application.GameEngines.ConnectFour.DTOs;

using GameHub.Domain.Enums.Games;

public record ConnectFourMoveResult
{
    public required bool Success { get; init; }
    public string? Code { get; init; }
    public string? Error { get; init; }
    public bool IsGameOver { get; init; }
    public PlayerColor? Winner { get; init; }

    public static ConnectFourMoveResult Fail(string code, string error) => new() { Success = false, Code = code, Error = error };

    public static ConnectFourMoveResult Ok(bool isGameOver, PlayerColor? winner) =>
        new() { Success = true, IsGameOver = isGameOver, Winner = winner };
}
