namespace GameHub.Presentation.RealTime;

using System.Text.Json;
using GameHub.Application.GameEngines;
using GameHub.Application.Matches.Services;
using GameHub.Application.Realtime;
using GameHub.Application.Realtime.Contracts;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using GameHub.Infrastructure.RealTime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

[Authorize]
public class MatchHub(
    GameActionPipeline pipeline,
    IMatchBroadcaster broadcaster,
    AppDbContext context,
    MatchPresence presence,
    UserConnectionRegistry registry) : Hub
{
    private sealed record Subscription(int MatchId, int ParticipantId);
    private Subscription Current => (Subscription)Context.Items[typeof(Subscription)]!;
    private int UserId => Context.User!.GetUserId();

    public override async Task OnConnectedAsync()
    {
        if (!int.TryParse(Context.GetHttpContext()?.Request.Query["matchId"], out var matchId))
        {
            Context.Abort();
            return;
        }

        var player = await context.Participants
            .Where(p => p.MatchId == matchId && p.UserId == UserId && p.Type == ParticipantType.Player
                && ((p.Match.Status == MatchStatus.Started && p.AbandonedAt == null)
                    || p.Match.Status == MatchStatus.Finished
                    || (p.Match.Status == MatchStatus.Canceled && p.Match.Revision > 0)))
            .Select(p => new { p.Id, p.Match.Status })
            .SingleOrDefaultAsync(Context.ConnectionAborted);
        if (player is null)
        {
            Context.Abort();
            return;
        }

        var change = player.Status == MatchStatus.Started
            ? presence.Connect(matchId, player.Id, MatchStatus.Started, Context.ConnectionId)
            : ConnectionChange.Unchanged;
        if (change == ConnectionChange.Expired)
        {
            Context.Abort();
            return;
        }

        Context.Items[typeof(Subscription)] = new Subscription(matchId, player.Id);
        registry.Add(Context.UserIdentifier!, Context.ConnectionId);
        try
        {
            var group = RealtimeGroups.Match(matchId);
            await Groups.AddToGroupAsync(Context.ConnectionId, group, Context.ConnectionAborted);

            // Una salida puede confirmarse entre la primera lectura y la suscripción.
            if (player.Status == MatchStatus.Started && !await context.Participants.AnyAsync(p =>
                p.Id == player.Id && (p.AbandonedAt == null || p.Match.Status != MatchStatus.Started), Context.ConnectionAborted))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, group);
                Context.Abort();
                return;
            }

            if (change == ConnectionChange.Reconnected)
                await Clients.OthersInGroup(group).SendAsync("PlayerReconnected", new { matchId, userId = UserId });

            await RequestSnapshot();
            await base.OnConnectedAsync();
        }
        catch
        {
            // El transporte puede cortarse mientras se envía el primer estado.
            await RemoveConnectionAsync();
            throw;
        }
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await RemoveConnectionAsync();
        await base.OnDisconnectedAsync(exception);
    }

    private async Task RemoveConnectionAsync()
    {
        if (Context.Items.Remove(typeof(Subscription), out var value) && value is Subscription player)
        {
            var disconnected = presence.Disconnect(player.MatchId, player.ParticipantId, Context.ConnectionId);
            registry.Remove(Context.UserIdentifier!, Context.ConnectionId);
            if (disconnected)
                await Clients.OthersInGroup(RealtimeGroups.Match(player.MatchId))
                    .SendAsync("PlayerDisconnected", new { player.MatchId, userId = UserId });
        }
    }

    public async Task SendAction(string actionType, JsonElement payload, int expectedRevision)
    {
        var match = await context.Matches.Include(m => m.Configurations).Include(m => m.Participants)
            .AsSingleQuery().SingleOrDefaultAsync(m => m.Id == Current.MatchId, Context.ConnectionAborted);
        if (match is null)
        {
            await broadcaster.RejectAsync(Context.ConnectionId, RejectionCodes.MatchNotFound,
                "No se encontró la partida.", Context.ConnectionAborted);
            return;
        }

        await pipeline.ExecuteAsync(match, UserId, Context.ConnectionId, expectedRevision,
            actionType, payload, Context.ConnectionAborted);
    }

    public Task RequestSnapshot()
        => broadcaster.SendSnapshotToConnectionAsync(Current.MatchId, UserId, Context.ConnectionId, Context.ConnectionAborted);
}
