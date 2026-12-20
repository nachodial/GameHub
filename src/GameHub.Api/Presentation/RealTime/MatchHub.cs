namespace GameHub.Presentation.RealTime;

using System.Text.Json;
using GameHub.Application.Realtime.Contracts;
using GameHub.Application.Matches.Services;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using GameHub.Infrastructure.RealTime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

[Authorize]
public class MatchHub(
    GameActionDispatcher dispatcher,
    IMatchBroadcaster broadcaster,
    AppDbContext context,
    ILogger<MatchHub> logger
) : Hub
{
    private const string MatchIdKey = "matchId";

    private readonly GameActionDispatcher _dispatcher = dispatcher;
    private readonly IMatchBroadcaster _broadcaster = broadcaster;
    private readonly AppDbContext _context = context;

    public override async Task OnConnectedAsync()
    {
        if (!int.TryParse(Context.GetHttpContext()?.Request.Query["matchId"], out var matchId))
        {
            Context.Abort();
            return;
        }

        var userId = Context.User?.GetUserId();
        var isParticipant = await _context.Participants.AnyAsync(participant =>
            participant.MatchId == matchId && participant.UserId == userId
            && (participant.Match.Status == MatchStatus.Started || participant.Match.Status == MatchStatus.Finished),
            Context.ConnectionAborted);
        if (!isParticipant)
        {
            Context.Abort();
            return;
        }

        Context.Items[MatchIdKey] = matchId;
        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Match(matchId), Context.ConnectionAborted);

        try
        {
            await SendSnapshotAsync(matchId, Context.ConnectionAborted);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Snapshot inicial falló para la partida {MatchId} (conexión {ConnectionId})", matchId, Context.ConnectionId);
        }

        await base.OnConnectedAsync();
    }

    public async Task SendAction(string actionType, JsonElement payload)
    {
        var matchId = (int)Context.Items[MatchIdKey]!;

        var match = await _context.Matches
            .Include(match => match.Game)
            .Include(match => match.Participants)
            .FirstOrDefaultAsync(match => match.Id == matchId, Context.ConnectionAborted);

        if (match is null)
        {
            await _broadcaster.RejectAsync(
                Context.ConnectionId,
                RejectionCodes.MatchNotFound,
                $"No se encontró la partida {matchId}.",
                Context.ConnectionAborted);
            return;
        }

        await _dispatcher.HandleActionAsync(match, Context.User!.GetUserId(), Context.ConnectionId, actionType, payload, Context.ConnectionAborted);
    }

    public Task RequestSnapshot() => SendSnapshotAsync((int)Context.Items[MatchIdKey]!, Context.ConnectionAborted);

    private async Task SendSnapshotAsync(int matchId, CancellationToken cancellationToken)
    {
        var match = await _context.Matches
            .Include(match => match.Game)
            .Include(match => match.Participants)
            .FirstOrDefaultAsync(match => match.Id == matchId, cancellationToken);

        if (match is null || match.Status is MatchStatus.Pending or MatchStatus.Canceled
            || !match.Participants.Any(player => player.UserId == Context.User!.GetUserId()))
            return;

        await _broadcaster.SendSnapshotToConnectionAsync(match, Context.ConnectionId, cancellationToken);
    }
}
