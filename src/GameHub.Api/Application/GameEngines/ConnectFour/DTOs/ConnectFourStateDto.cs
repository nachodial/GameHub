namespace GameHub.Application.GameEngines.ConnectFour.DTOs;

using GameHub.Domain.Entities.Games;
using GameHub.Domain.Enums.Games;
using GameHub.Domain.Constants;

public record ConnectFourStateDto
{
    public int[][] BoardState { get; set; } = [];
    public PlayerColor Turn { get; set; }

    public static ConnectFourStateDto FromState(ConnectFourInstance state)
    {
        return new ConnectFourStateDto
        {
            BoardState = state.BoardState.Select(r => (int[])r.Clone()).ToArray(),
            Turn = state.Turn
        };
    }
}

/// <summary>Códigos de rechazo propios del juego (<c>connect-four.*</c>).</summary>
public static class ConnectFourCodes
{
    public const string NotYourTurn = $"{GameModuleKeys.ConnectFour}.not_your_turn";
    public const string InvalidColumn = $"{GameModuleKeys.ConnectFour}.invalid_column";
    public const string ColumnFull = $"{GameModuleKeys.ConnectFour}.column_full";
}
