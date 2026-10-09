namespace GameHub.Application.GameEngines.ConnectFour.DTOs;

using GameHub.Domain.Entities.Games;
using GameHub.Domain.Enums.Games;

public record GameStateUpdatedResponse
{
    public int[][] BoardState { get; set; } = [];
    public PlayerColor Turn { get; set; }

    public static GameStateUpdatedResponse FromState(ConnectFourInstance state)
    {
        return new GameStateUpdatedResponse
        {
            BoardState = state.BoardState,
            Turn = state.Turn
        };
    }
}