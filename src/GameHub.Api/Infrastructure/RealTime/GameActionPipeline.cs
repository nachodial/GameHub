namespace GameHub.Infrastructure.RealTime;

using System.Security.Claims;
using System.Text.Json;
using GameHub.Application.GameEngines;
using GameHub.Application.Matches.Services;
using GameHub.Application.Realtime.Contracts;
using GameHub.Application.Realtime.DTOs;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Pipeline único de acciones del <c>MatchHub</c>: valida lo genérico
/// (participante, asiento, partida en curso), delega al juego interno, incrementa
/// la revisión, persiste (con control de concurrencia por <see cref="Match.Revision"/>)
/// y emite <c>StateUpdated</c> — y <c>MatchEnded</c> si el juego terminó.
/// </summary>
public sealed class GameActionPipeline(
    AppDbContext context,
    IServiceProvider serviceProvider,
    IMatchBroadcaster broadcaster,
    ILogger<GameActionPipeline> logger)
{
    private readonly AppDbContext _context = context;
    private readonly IServiceProvider _serviceProvider = serviceProvider;
    private readonly IMatchBroadcaster _broadcaster = broadcaster;
    private readonly ILogger<GameActionPipeline> _logger = logger;

    public async Task ExecuteAsync(
        Match match,
        ClaimsPrincipal user,
        string connectionId,
        string actionType,
        JsonElement payload,
        CancellationToken ct)
    {
        var caller = match.Participants.FirstOrDefault(p => p.UserId == user.GetUserId());
        if (caller is null)
        {
            await _broadcaster.RejectAsync(connectionId, RejectionCodes.NotParticipant, "No participás de esta partida.", ct);
            return;
        }

        if (match.Status != MatchStatus.Started || match.EndedAt is not null)
        {
            await _broadcaster.RejectAsync(connectionId, RejectionCodes.MatchNotInProgress, "La partida no se encuentra en curso.", ct);
            return;
        }

        if (caller.Type != ParticipantType.Player || caller.Seat is null)
        {
            await _broadcaster.RejectAsync(connectionId, RejectionCodes.NotPlayer, "Los espectadores no pueden jugar.", ct);
            return;
        }

        GameActionOutcome outcome;
        try
        {
            var game = _serviceProvider.GetRequiredKeyedService<IInternalGame>(match.Game.GameModule);
            outcome = await game.HandleActionAsync(new(match, caller, actionType, payload), ct);
        }
        catch (JsonException)
        {
            outcome = new GameActionOutcome.Rejected(RejectionCodes.InvalidPayload, "Acción mal formada.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en la acción {ActionType} de la partida {MatchId}", actionType, match.Id);
            outcome = new GameActionOutcome.Rejected(RejectionCodes.Internal, "Error interno.");
        }

        if (outcome is GameActionOutcome.Rejected rejected)
        {
            await _broadcaster.RejectAsync(connectionId, rejected.Code, rejected.Message, ct);
            return;
        }

        var applied = (GameActionOutcome.Applied)outcome;

        // La revisión hace las veces de lock optimista: si otra acción guardó antes,
        // este UPDATE no encuentra la revisión leída y EF lanza el conflicto.
        match.Revision++;
        if (applied.Result is { } result) MatchLifecycle.ApplyResult(match, result);

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await _broadcaster.RejectAsync(connectionId, RejectionCodes.Conflict,
                "La partida cambió mientras jugabas. Resincronizate.", ct);
            return;
        }

        await _broadcaster.BroadcastStateAsync(match, ct);
        if (applied.Result is not null)
            await _broadcaster.BroadcastEndedAsync(match, ct);
    }
}
