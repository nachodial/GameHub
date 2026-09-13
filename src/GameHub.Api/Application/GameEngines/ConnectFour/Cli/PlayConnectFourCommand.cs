namespace GameHub.Application.GameEngines.ConnectFour.Cli;

using GameHub.Application.Common.Interfaces;
using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Domain.Entities.Games;
using GameHub.Domain.Enums.Games;
using GameHub.Infrastructure.Extensions;
using Serilog;

public class PlayConnectFourCommand : ICliCommand
{
    public string CommandName => "play:connect-four";

    private ConnectFourInstance match = ConnectFourEngine.InitEmptyGame();
    private PlayerColor turn = PlayerColor.Red;

    public async Task ExecuteAsync(CliArguments args)
    {
        Log.Information("Iniciando juego de connect-four");
        ConnectFourMoveResult? result = null;

        do
        {
            Console.Clear();
            Console.WriteLine($"Turno de: {turn}");
            DisplayBoard();
            Console.WriteLine("Ingresa una columna: ");
            string? line = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(line))
            {
                Console.WriteLine("Invalid input.");
                continue;
            }

            if (!int.TryParse(line.Trim(), out int column))
            {
                Console.WriteLine("Please enter a valid integer.");
                continue;
            }

            //normalizar columna a index basado en 0
            column = int.Max(0, column - 1);

            if (!ConnectFourEngine.ValidateTurn(match, turn))
            {
                Console.WriteLine($"No es el turno de {turn}.");
                ConnectFourEngine.AdvanceTurn(match);
                continue;
            }

            try
            {
                result = ConnectFourEngine.TryPlacePiece(match, column, turn);
            }
            catch (System.Exception e)
            {
                Console.BackgroundColor = ConsoleColor.Red;
                Console.WriteLine($"No fue posible ejecutar el movimiento, ocurrió un error inesperado: {e.Message}.");
                Console.ResetColor();
                continue;
            }

            if (!string.IsNullOrEmpty(result.Error))
            {
                Console.BackgroundColor = ConsoleColor.Red;
                Console.WriteLine($"No fue posible ejecutar el movimiento: {result.Error}.");
                Console.ResetColor();
            }
            else
            {
                turn = match.Turn;
            }

        } while (result == null || !result.IsGameOver);

        Console.Clear();
        Console.WriteLine($"JUEGO TERMINADO - GANA {result.Winner.ToString()?.ToUpper()}");
        DisplayBoard();
    }

    void DisplayBoard()
    {
        var board = match.BoardState;

        foreach (int[] row in board)
        {
            foreach (int cell in row)
            {
                if (cell != 0)
                {
                    PlayerColor color = (PlayerColor)cell;
                    if (color == PlayerColor.Red)
                        Console.ForegroundColor = ConsoleColor.Red;
                    else
                        Console.ForegroundColor = ConsoleColor.Yellow;

                    Console.Write($"{color.ToString()[0]} ");
                    Console.ResetColor();
                }
                else
                    Console.Write($"{cell} ");
            }
            Console.WriteLine();
        }
    }
}
