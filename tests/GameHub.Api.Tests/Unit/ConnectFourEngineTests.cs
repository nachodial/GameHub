using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Application.GameEngines.ConnectFour.Services;
using GameHub.Domain.Entities.Games;
using GameHub.Domain.Enums.Games;

namespace GameHub.Tests.Unit;

/// <summary>
/// Casos del motor: columnas fuera de rango, columnas llenas, victoria en los cuatro
/// ejes y en ambos sentidos, empate por tablero lleno, y "última ficha que gana y
/// llena el tablero a la vez" (debe ser victoria, no empate).
/// </summary>
public class ConnectFourEngineTests
{
    private static ConnectFourInstance NewInstance() => ConnectFourEngine.InitEmptyGame();

    // ── Límites de columna ───────────────────────────────────────

    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    [InlineData(100)]
    public void TryPlacePiece_WhenColumnOutOfRange_FailsWithInvalidColumn(int column)
    {
        var state = NewInstance();

        var result = ConnectFourEngine.TryPlacePiece(state, column, PlayerColor.Red);

        Assert.False(result.Success);
        Assert.Equal(ConnectFourCodes.InvalidColumn, result.Code);
        Assert.Null(result.Winner);
        // el tablero queda intacto
        Assert.True(state.BoardState.SelectMany(r => r).All(cell => cell == 0));
    }

    [Fact]
    public void TryPlacePiece_WhenColumnFull_FailsWithColumnFull()
    {
        var state = NewInstance();
        // Dos fichas por par de columnas: cada columna se llena de abajo hacia arriba
        // con colores alternados (nunca arma 4 en línea) → luego rechaza por llena.
        PlayAlternating(state, [0, 0, 1, 1, 0, 0, 1, 1, 0, 0, 1, 1]);

        var result = ConnectFourEngine.TryPlacePiece(state, 0, PlayerColor.Red);

        Assert.False(result.Success);
        Assert.Equal(ConnectFourCodes.ColumnFull, result.Code);
    }

    // ── Turno ────────────────────────────────────────────────────

    [Fact]
    public void TryPlacePiece_WhenNotMyTurn_FailsWithNotYourTurn()
    {
        var state = NewInstance(); // Turn = Red

        var result = ConnectFourEngine.TryPlacePiece(state, 0, PlayerColor.Yellow);

        Assert.False(result.Success);
        Assert.Equal(ConnectFourCodes.NotYourTurn, result.Code);
    }

    [Fact]
    public void TryPlacePiece_WhenGameAlreadyWon_FailsAsNotInProgress()
    {
        var state = NewInstance();
        PlayAlternating(state, [3, 0, 3, 1, 3, 2, 3]); // victoria vertical de rojo

        var result = ConnectFourEngine.TryPlacePiece(state, 6, PlayerColor.Yellow);

        Assert.False(result.Success);
        Assert.Equal("core.match_not_in_progress", result.Code);
    }

    // ── Victoria ─────────────────────────────────────────────────

    [Fact]
    public void TryPlacePiece_VerticalWin_DetectsWinner()
    {
        var state = NewInstance();

        var result = PlayAlternating(state, [3, 0, 3, 1, 3, 2, 3]);

        Assert.True(result.Success);
        Assert.True(result.IsGameOver);
        Assert.Equal(PlayerColor.Red, result.Winner);
        Assert.Equal(PlayerColor.Red, state.Winner);
    }

    [Fact]
    public void TryPlacePiece_HorizontalWin_DetectsWinner()
    {
        var state = NewInstance();

        var result = PlayAlternating(state, [6, 0, 5, 1, 4, 2, 3]);

        Assert.True(result.Success);
        Assert.Equal(PlayerColor.Red, state.Winner);
    }

    [Fact]
    public void TryPlacePiece_DiagonalAscendingWin_DetectsWinner()
    {
        // Diagonal / de rojo: (5,3), (4,4), (3,5), (2,6). La última ficha cae en la
        // fila 2 de la col 6 y los amarillos intercalados no forman 4 en línea.
        var state = NewInstance();

        var result = PlayAlternating(state, [3, 0, 4, 1, 4, 1, 5, 2, 5, 2, 5, 6, 6, 5, 6, 5, 6]);

        Assert.True(result.Success);
        Assert.Equal(PlayerColor.Red, state.Winner);
    }

    /// <summary>
    /// Eje "/" verificado directo con CheckVictory: Rojo en (5,0), (4,1), (3,2), (2,3)
    /// forma la diagonal ascendente en ambos extremos de la línea.
    /// </summary>
    [Theory]
    [InlineData(5, 0)]
    [InlineData(4, 1)]
    [InlineData(3, 2)]
    [InlineData(2, 3)]
    public void CheckVictory_DiagonalAscendingWithFourAdjacentReds_IsTrue(int row, int col)
    {
        int[][] board = [
            [0, 0, 0, 0, 0, 0, 0],
            [0, 0, 0, 0, 0, 0, 0],
            [0, 0, 0, (int)PlayerColor.Red, 0, 0, 0],
            [0, 0, (int)PlayerColor.Red, 0, 0, 0, 0],
            [0, (int)PlayerColor.Red, 0, 0, 0, 0, 0],
            [(int)PlayerColor.Red, 0, 0, 0, 0, 0, 0],
        ];

        Assert.True(ConnectFourEngine.CheckVictory(board, row, col, PlayerColor.Red));
    }

    /// <summary>Eje "\" con rojo en (2,0), (3,1), (4,2), (5,3).</summary>
    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    public void CheckVictory_DiagonalDescendingWithFourAdjacentReds_IsTrue(int row, int col)
    {
        int[][] board = [
            [0, 0, 0, 0, 0, 0, 0],
            [0, 0, 0, 0, 0, 0, 0],
            [(int)PlayerColor.Red, 0, 0, 0, 0, 0, 0],
            [0, (int)PlayerColor.Red, 0, 0, 0, 0, 0],
            [0, 0, (int)PlayerColor.Red, 0, 0, 0, 0],
            [0, 0, 0, (int)PlayerColor.Red, 0, 0, 0],
        ];

        Assert.True(ConnectFourEngine.CheckVictory(board, row, col, PlayerColor.Red));
    }

    // ── Comportamiento de posiciones intermedias ────────────────

    private const int R = (int)PlayerColor.Red;
    private const int Y = (int)PlayerColor.Yellow;

    /// <summary>
    /// Tablero con una sola celda libre (fila superior, columna 6), diseñado para que
    /// la ficha roja colocada ahí no forme 4 en línea (vecinos (0,5), (1,5) y (1,6)
    /// no rojos; las diagonales desde el borde superior derecho quedan fuera del
    /// tablero). Con esta base, el mismo tablero forzando (1..3, 6) rojo da la
    /// "última ficha que gana y llena a la vez".
    /// </summary>
    private static int[][] AlmostFullBoard() => [
        [R, Y, R, Y, R, Y, 0],
        [R, Y, R, R, Y, Y, Y],
        [R, R, Y, Y, R, R, Y],
        [Y, Y, R, R, Y, Y, R],
        [R, R, Y, Y, R, R, Y],
        [Y, Y, R, R, Y, Y, R],
    ];

    [Fact]
    public void TryPlacePiece_WhenLastPieceWinsAndFillsBoard_IsVictoryNotDraw()
    {
        var state = NewInstance();
        state.BoardState = AlmostFullBoard();

        // columna 6, filas 1..3 en rojo: al caer la ficha en (0,6) se arma vertical
        // de 4 y el tablero queda lleno a la vez.
        state.BoardState[1][6] = R;
        state.BoardState[2][6] = R;
        state.BoardState[3][6] = R;
        state.Turn = PlayerColor.Red;

        var result = ConnectFourEngine.TryPlacePiece(state, 6, PlayerColor.Red);

        Assert.True(result.Success);
        Assert.True(result.IsGameOver);
        Assert.Equal(PlayerColor.Red, result.Winner); // victoria antes que empate
        Assert.Equal(PlayerColor.Red, state.Winner);
    }

    [Fact]
    public void TryPlacePiece_WhenLastPieceHasNoWinner_IsDraw()
    {
        var state = NewInstance();
        state.BoardState = AlmostFullBoard();
        state.Turn = PlayerColor.Red;

        var result = ConnectFourEngine.TryPlacePiece(state, 6, PlayerColor.Red);

        Assert.True(result.Success);
        Assert.True(result.IsGameOver);
        Assert.Null(result.Winner);
        Assert.Null(state.Winner);
        Assert.True(ConnectFourEngine.BoardIsFull(state));
    }

    // ── Helpers ──────────────────────────────────────────────────

    /// <summary>Aplica movimientos alternados empezando por rojo.</summary>
    private static ConnectFourMoveResult PlayAlternating(ConnectFourInstance state, int[] columns)
    {
        var colors = new[] { PlayerColor.Red, PlayerColor.Yellow };
        var result = default(ConnectFourMoveResult);

        for (var i = 0; i < columns.Length; i++)
        {
            result = ConnectFourEngine.TryPlacePiece(state, columns[i], colors[i % colors.Length]);
            Assert.True(result.Success, $"Fallo el movimiento {i} en columna {columns[i]}: {result.Error}");
        }

        return result;
    }
}
