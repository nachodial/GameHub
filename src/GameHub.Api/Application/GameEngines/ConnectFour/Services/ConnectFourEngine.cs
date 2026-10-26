using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Domain.Entities.Games;
using GameHub.Domain.Enums.Games;
using GameHub.Application.Realtime.Contracts;

public static class ConnectFourEngine
{
    public const int Columns = 7;
    public const int Rows = 6;

    public static ConnectFourInstance InitEmptyGame(PlayerColor? startingColor = null)
    {
        return new ConnectFourInstance
        {
            BoardState = [
                new int[Columns],
                new int[Columns],
                new int[Columns],
                new int[Columns],
                new int[Columns],
                new int[Columns],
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
            return ConnectFourMoveResult.Fail(RejectionCodes.MatchNotInProgress, $"La partida ya está terminada. Fue ganada por {state.Winner}");
        }

        if (state.Turn != color)
            return ConnectFourMoveResult.Fail(ConnectFourCodes.NotYourTurn, $"No es el turno de {color}.");

        if (column < 0 || column >= Columns)
            return ConnectFourMoveResult.Fail(ConnectFourCodes.InvalidColumn, "La columna seleccionada se sale del tablero");

        // Fila 0 = fila superior: buscamos la celda libre con el mayor índice (fondo del tablero).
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
            return ConnectFourMoveResult.Fail(ConnectFourCodes.ColumnFull, "La columna seleccionada no tiene espacio libre");
        }

        // copia el tablero y reasigna la referencia para evitar configurar un comparador de json manual
        var board = state.BoardState.Select(row => (int[])row.Clone()).ToArray();
        board[(int)freeRow][column] = (int)color;
        state.BoardState = board;

        // Victoria primero: si la última ficha gana y llena el tablero a la vez, es victoria.
        if (CheckVictory(board, (int)freeRow, column, color))
        {
            state.Winner = color;
            return ConnectFourMoveResult.Ok(true, color);
        }

        // Empate: tablero lleno sin ganador (ninguna celda de la fila superior está vacía).
        if (BoardIsFull(state))
        {
            return ConnectFourMoveResult.Ok(true, null);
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

    /// <summary>Empate sin ganador: el tablero quedó lleno.</summary>
    public static bool BoardIsFull(ConnectFourInstance state)
        => state.BoardState.Length > 0 && state.BoardState[0].All(cell => cell != 0);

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