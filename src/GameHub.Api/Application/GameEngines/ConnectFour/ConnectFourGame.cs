namespace GameHub.Application.GameEngines.ConnectFour;

using System.Text.Json;
using GameHub.Application.GameEngines;
using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Application.GameEngines.ConnectFour.Methods;
using GameHub.Application.Realtime.Contracts;
using GameHub.Application.Realtime.DTOs;
using GameHub.Domain.Entities;
using GameHub.Domain.Entities.Games;
using GameHub.Domain.Enums;
using GameHub.Domain.Enums.Games;
using GameHub.Domain.Matches;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Implementación de <see cref="IInternalGame"/> para Connect Four. <br/>
/// Invariante del juego: Seat 1 = Red, Seat 2 = Yellow, y el asiento 1 tiene el primer turno.
/// </summary>
public class ConnectFourGame(AppDbContext context) : IInternalGame
{
    private readonly AppDbContext _context = context;
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public bool SupportsPlayerLimits(int minimum, int? maximum) => minimum == 2 && maximum == 2;

    public bool SupportsConfiguration(Match match) => true;

    public bool IsSeatAvailable(Match match, int seat)
        => seat is 1 or 2 && !match.Participants.Any(player => player.Seat == seat);

    public int? GetNextAvailableSeat(Match match)
    {
        if (IsSeatAvailable(match, 1)) return 1;
        if (IsSeatAvailable(match, 2)) return 2;
        return null;
    }

    public bool HasValidSeats(Match match)
    {
        var seats = match.Participants.Where(player => player.IsPlayer).Select(player => player.Seat).ToArray();
        return seats.Length == 2 && seats.Contains(1) && seats.Contains(2);
    }

    public Task InitializeAsync(Match match, CancellationToken ct)
    {
        var instance = ConnectFourEngine.InitEmptyGame(); // Turn = Red = asiento 1
        // Por navegación, no por MatchId numérico: cuando la partida se crea como
        // Started, su Id aún puede no existir y EF lo resuelve al guardar.
        instance.Match = match;
        _context.ConnectFourInstances.Add(instance);
        return Task.CompletedTask;
    }

    public async Task<GameActionOutcome> HandleActionAsync(GameActionContext ctx, CancellationToken ct)
    {
        if (ctx.ActionType != ServerMethod.PlacePiece.Value)
            return new GameActionOutcome.Rejected(RejectionCodes.UnknownAction, $"Acción desconocida: {ctx.ActionType}");

        PlacePieceAction? action;
        try
        {
            action = ctx.Payload.Deserialize<PlacePieceAction>(_json);
        }
        catch (JsonException)
        {
            action = null;
        }

        // Deserialize nunca debe devolver null para un record no nullable; si ocurre,
        // el payload era inadecuado y la acción es inválida.
        if (action is null)
            return new GameActionOutcome.Rejected(RejectionCodes.InvalidPayload, "Falta la columna.");

        var state = await _context.ConnectFourInstances.FindAsync([ctx.Match.Id], ct);
        if (state is null)
            return new GameActionOutcome.Rejected(RejectionCodes.Internal, "La partida no tiene estado inicial.");

        var color = SeatToColor(ctx.Caller.Seat!.Value);
        if (color is null)
            return new GameActionOutcome.Rejected(RejectionCodes.NotPlayer, $"El asiento {ctx.Caller.Seat} no corresponde a un jugador de Connect Four.");

        //aplicar movimiento
        var result = ConnectFourEngine.TryPlacePiece(state, action.Column, color.Value);

        if (!result.Success)
            return new GameActionOutcome.Rejected(result.Code ?? RejectionCodes.Internal, result.Error ?? "Movimiento rechazado.");

        if (result.IsGameOver)
        {
            if (result.Winner is { } winner)
                return new GameActionOutcome.Applied(new(MatchEndReason.Win, [(int)winner]));

            return new GameActionOutcome.Applied(new(MatchEndReason.Draw, []));
        }

        return new GameActionOutcome.Applied(null);
    }

    public Task<MatchResult?> HandleAbandonmentAsync(Match match, Participant leavingPlayer, CancellationToken cancellationToken)
    {
        var opponent = match.Participants.Single(player =>
            player.Type == ParticipantType.Player && player.Seat != leavingPlayer.Seat);
        var result = new MatchResult(MatchEndReason.Abandoned, [opponent.Seat!.Value]);
        return Task.FromResult<MatchResult?>(result);
    }

    public async Task<GameSnapshot?> GetSnapshotAsync(Match match, CancellationToken ct)
    {
        var state = await _context.ConnectFourInstances.FindAsync([match.Id], ct);
        if (state is null)
            return null;

        // Seat = color
        var activeSeats = state.Winner is null && !ConnectFourEngine.BoardIsFull(state)
            ? [(int)state.Turn]
            : Array.Empty<int>();

        return new GameSnapshot(ConnectFourStateDto.FromState(state), activeSeats);
    }

    /// <summary>
    /// Mapeo local asiento → color. Es un invariante del módulo: si se agregan otros
    /// juegos o modos con más asientos, este mapeo deja de ser válido y hay que
    /// revisarlo (no derivan automáticamente).
    /// </summary>
    private static PlayerColor? SeatToColor(int seat)
    {
        const PlayerColor seat1Color = PlayerColor.Red;
        const PlayerColor seat2Color = PlayerColor.Yellow;

        if (seat == 1) return seat1Color;
        if (seat == 2) return seat2Color;
        return null;
    }
}
