namespace GameHub.Tests.Infrastructure.ConnectFourV2;

using System.Text.Json;
using GameHub.Application.GameEngines;
using GameHub.Application.GameEngines.ConnectFour;
using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Application.GameEngines.ConnectFour.Methods;
using GameHub.Application.Realtime.Contracts;
using GameHub.Domain.Entities;
using GameHub.Domain.Entities.Games;
using GameHub.Domain.Enums;
using GameHub.Domain.Enums.Games;
using GameHub.Domain.Matches;
using GameHub.Infrastructure.Data;

internal sealed class MoveHistoryGame(AppDbContext context) : IInternalGame
{
    private readonly ConnectFourGame _rules = new(context);

    public bool SupportsPlayerLimits(int minimum, int? maximum) => _rules.SupportsPlayerLimits(minimum, maximum);
    public bool SupportsConfiguration(Match match) => _rules.SupportsConfiguration(match);
    public bool HasValidSeats(Match match) => _rules.HasValidSeats(match);
    public bool IsSeatAvailable(Match match, int seat) => _rules.IsSeatAvailable(match, seat);
    public int? GetNextAvailableSeat(Match match) => _rules.GetNextAvailableSeat(match);
    public Task<MatchResult?> HandleAbandonmentAsync(Match match, Participant player, CancellationToken ct)
        => _rules.HandleAbandonmentAsync(match, player, ct);

    public Task InitializeAsync(Match match, CancellationToken ct)
    {
        context.Set<MoveHistory>().Add(new MoveHistory { Match = match });
        return Task.CompletedTask;
    }

    public async Task<GameActionOutcome> HandleActionAsync(GameActionContext action, CancellationToken ct)
    {
        if (action.ActionType != ServerMethod.PlacePiece.Value)
            return new GameActionOutcome.Rejected(RejectionCodes.UnknownAction, "Acción desconocida.");
        if (action.Payload.Deserialize<PlacePieceAction>(JsonSerializerOptions.Web) is not { } move)
            return new GameActionOutcome.Rejected(RejectionCodes.InvalidPayload, "Falta la columna.");

        var history = await context.Set<MoveHistory>().FindAsync([action.Match.Id], ct)
            ?? throw new InvalidOperationException("Falta el historial de la partida.");
        var board = Replay(history);
        var result = ConnectFourEngine.TryPlacePiece(board, move.Column, (PlayerColor)action.Caller.Seat!.Value);
        if (!result.Success)
            return new GameActionOutcome.Rejected(result.Code!, result.Error!);

        history.Columns = [.. history.Columns, move.Column];
        MatchResult? end = result.Winner is { } winner ? new(MatchEndReason.Win, [(int)winner])
            : result.IsGameOver ? new(MatchEndReason.Draw, []) : null;
        return new GameActionOutcome.Applied(end);
    }

    public async Task<GameSnapshot?> GetSnapshotAsync(Match match, CancellationToken ct)
    {
        var history = await context.Set<MoveHistory>().FindAsync([match.Id], ct);
        if (history is null)
            return null;

        var board = Replay(history);
        return new GameSnapshot(ConnectFourStateDto.FromState(board),
            board.Winner is null && !ConnectFourEngine.BoardIsFull(board) ? [(int)board.Turn] : []);
    }

    private static ConnectFourInstance Replay(MoveHistory history)
    {
        var board = ConnectFourEngine.InitEmptyGame();
        foreach (var column in history.Columns)
        {
            var move = ConnectFourEngine.TryPlacePiece(board, column, board.Turn);
            if (!move.Success)
                throw new InvalidOperationException(move.Error);
        }
        return board;
    }
}
