namespace GameHub.Presentation.RealTime;

using System.Text.Json;
using GameHub.Application.Realtime.Contracts;
using GameHub.Application.Realtime.DTOs;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using GameHub.Infrastructure.RealTime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Hub de partidas, maneja conexión, snapshot y las recibe las acciones del jugador para delegarlas al engine adecuado
/// </summary>
[Authorize]
public class MatchHub(
    GameActionDispatcher dispatcher,
    MatchBroadcaster broadcaster,
    AppDbContext context,
    ILogger<MatchHub> logger
) : Hub
{
    private const string MatchIdKey = "matchId";

    private readonly GameActionDispatcher _dispatcher = dispatcher;
    private readonly MatchBroadcaster _broadcaster = broadcaster;
    private readonly AppDbContext _context = context;

    public override async Task OnConnectedAsync()
    {
        if (!int.TryParse(Context.GetHttpContext()?.Request.Query["matchId"], out var matchId))
        {
            Context.Abort();
            return;
        }

        var userId = Context.User?.GetUserId();
        var isParticipant = await _context.Participants.AnyAsync(p => p.MatchId == matchId && p.UserId == userId, Context.ConnectionAborted);
        if (!isParticipant)
        {
            Context.Abort();
            return;
        }

        Context.Items[MatchIdKey] = matchId;
        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Match(matchId), Context.ConnectionAborted);

        // Enviar snapshot del estado actual de la partida en caso de estar reconectando
        try
        {
            await SendSnapshotAsync(matchId, Context.ConnectionAborted);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Snapshot inicial falló para la partida {MatchId} (conexión {ConnectionId})", matchId, Context.ConnectionId);
        }

        await base.OnConnectedAsync();
    }

    public async Task SendAction(string actionType, JsonElement payload)
    {
        var matchId = (int)Context.Items[MatchIdKey]!;

        var match = await _context.Matches
            .Include(m => m.Game)
            .Include(m => m.Participants)
            .FirstOrDefaultAsync(m => m.Id == matchId, Context.ConnectionAborted);

        if (match is null)
        {
            await _broadcaster.RejectAsync(
                Context.ConnectionId,
                RejectionCodes.MatchNotFound,
                $"No se encontró la partida {matchId}.",
                Context.ConnectionAborted);
            return;
        }

        // Validación genérica (participante, partida en curso, asiento), ejecución del juego y broadcast viven en el pipeline.
        await _dispatcher.HandleActionAsync(match, Context.User!, Context.ConnectionId, actionType, payload, Context.ConnectionAborted);
    }

    /// <summary>
    /// Resincronización bajo demanda, manda el snapshot solo al caller
    /// </summary>
    public Task RequestSnapshot() => SendSnapshotAsync((int)Context.Items[MatchIdKey]!, Context.ConnectionAborted);

    /// <summary>
    /// Snapshot del estado actual de la partida
    /// </summary>
    private async Task SendSnapshotAsync(int matchId, CancellationToken ct)
    {
        var match = await _context.Matches
            .Include(m => m.Game)
            .Include(m => m.Participants)
            .FirstOrDefaultAsync(m => m.Id == matchId, ct);

        if (match is null || match.Status is MatchStatus.Pending or MatchStatus.Canceled)
            return;

        await _broadcaster.SendSnapshotToConnectionAsync(match, Context.ConnectionId, ct);
    }
}
