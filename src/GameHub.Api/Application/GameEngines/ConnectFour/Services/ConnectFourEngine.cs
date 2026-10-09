using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Domain.Entities.Games;
using GameHub.Domain.Enums.Games;
using Microsoft.EntityFrameworkCore.Update.Internal;

public static class ConnectFourEngine
{
    public static ConnectFourInstance InitEmptyGame(PlayerColor? startingColor = null)
    {
        return new ConnectFourInstance
        {
            BoardState = [
                new int[7],
                new int[7],
                new int[7],
                new int[7],
                new int[7],
                new int[7],
            ],
            Turn = startingColor ?? PlayerColor.Red
        };
    }

    public static bool ValidateTurn(ConnectFourInstance state, PlayerColor color)
    {
        return state.Turn == color;
    }

    public static void AdvanceTurn(ConnectFourInstance state)
    {
        if (state.Turn == PlayerColor.Red)
        {
            state.Turn = PlayerColor.Yellow;
        }
        else
        {
            state.Turn = PlayerColor.Red;
        }
    }

    public static ConnectFourMoveResult TryPlacePiece(ConnectFourInstance state, int column, PlayerColor color)
    {
        if (state.Winner != null)
        {
            return ConnectFourMoveResult.Fail($"La partida ya está terminada. Fue ganada por {state.Winner}");
        }

        if (state.Turn != color)
            return ConnectFourMoveResult.Fail($"No es el turno de {color}.");

        if (column >= state.BoardState[0].Length)
            return ConnectFourMoveResult.Fail("La columna seleccionada se sale del tablero");

        int? freeRow = null;
        for (int row = 0; row < state.BoardState.Length; row++)
        {
            if (state.BoardState[row][column] == 0)
            {
                freeRow = row;
            }
        }

        if (freeRow == null)
        {
            return ConnectFourMoveResult.Fail("La columna seleccionada no tiene espacio libre");
        }

        state.BoardState[(int)freeRow][column] = (int)color;

        if (CheckVictory(state.BoardState, (int)freeRow, column, color))
        {
            state.Winner = color;
            return ConnectFourMoveResult.Ok(true, color);
        }

        //mover turno
        AdvanceTurn(state);
        return ConnectFourMoveResult.Ok(false, default);
    }

    private static readonly (int dRow, int dCol)[] Axes =
    [
        (0, 1),   // horizontal
        (1, 0),   // vertical
        (1, 1),   // diagonal \
        (1, -1),  // diagonal /
    ];

    public static bool CheckVictory(int[][] board, int row, int col, PlayerColor color)
    {
        foreach (var (dRow, dCol) in Axes)
        {
            int count = 1
                + CountDirection(board, row, col, dRow, dCol, color)
                + CountDirection(board, row, col, -dRow, -dCol, color);

            if (count >= 4)
                return true;
        }
        return false;
    }

    private static int CountDirection(int[][] board, int row, int col, int dRow, int dCol, PlayerColor color)
    {
        int count = 0;
        int r = row + dRow, c = col + dCol;

        while (r >= 0 && r < board.Length && c >= 0 && c < board[0].Length && board[r][c] == (int)color)
        {
            count++;
            r += dRow;
            c += dCol;
        }

        return count;
    }
}