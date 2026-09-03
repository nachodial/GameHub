namespace GameHub.Application.GameEngines.ConnectFour.Cli;

using System.Text.RegularExpressions;
using GameHub.Application.Common.interfaces;
using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Domain.Entities.Games;
using GameHub.Domain.Enums.Games;
using GameHub.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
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
            DisplayBoard();

            Console.Write("Enter column: ");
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

            result = ConnectFourEngine.TryPlacePiece(match, column, turn);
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

        Console.WriteLine();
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
                Console.Write($"{cell} ");
            }
            Console.WriteLine();
        }
    }
}
