namespace GameHub.Presentation.RealTime;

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
public class RealtimeHub(
    ConnectedUsersPresence users,
    MatchPresence presence,
    UserConnectionRegistry registry,
    AppDbContext context) : Hub
{
    private const string SubscriptionsKey = "subscriptions";
    private Dictionary<int, int> Subscriptions => (Dictionary<int, int>)Context.Items[SubscriptionsKey]!;
    private int UserId => Context.User!.GetUserId();

    public async Task JoinMatchGroup(int matchId)
    {
        var allowed = context.Participants.Where(p =>
            p.MatchId == matchId && p.UserId == UserId && p.Type == ParticipantType.Player
            && (p.AbandonedAt == null || p.Match.Status != MatchStatus.Started));
        var player = await allowed.Select(p => new { p.Id, p.Match.Status })
            .SingleOrDefaultAsync(Context.ConnectionAborted);
        if (player is null)
            throw new HubException(RejectionCodes.NotParticipant);

        var change = player.Status == MatchStatus.Pending
            ? await ConnectPendingAsync(matchId, player.Id)
            : ConnectionChange.Unchanged;
        if (change == ConnectionChange.Expired)
            throw new HubException(RejectionCodes.NotParticipant);

        Subscriptions[matchId] = player.Id;
        var group = RealtimeGroups.Match(matchId);
        await Groups.AddToGroupAsync(Context.ConnectionId, group, Context.ConnectionAborted);
        if (!await allowed.AnyAsync(p => p.Id == player.Id, Context.ConnectionAborted))
        {
            await LeaveMatchGroup(matchId);
            throw new HubException(RejectionCodes.NotParticipant);
        }

        if (change == ConnectionChange.Reconnected)
            await Clients.OthersInGroup(group).SendAsync("PlayerReconnected", new { matchId, userId = UserId });
    }

    private async Task<ConnectionChange> ConnectPendingAsync(int matchId, int participantId)
    {
        // Coordinar la reconexión con el FOR UPDATE de la limpieza sin bloquear durante el envío a SignalR.
        var ct = Context.ConnectionAborted;
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        await context.Database.SqlQuery<int>($"""SELECT "Id" FROM "Matches" WHERE "Id" = {matchId} FOR SHARE""")
            .ToListAsync(ct);
        var player = await context.Participants.Where(p => p.Id == participantId)
            .Select(p => new { p.Match.Status }).SingleOrDefaultAsync(ct);
        if (player is null)
            return ConnectionChange.Expired;

        return player.Status == MatchStatus.Pending
            ? presence.Connect(matchId, participantId, MatchStatus.Pending, Context.ConnectionId)
            : ConnectionChange.Unchanged;
    }

    public async Task LeaveMatchGroup(int matchId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, RealtimeGroups.Match(matchId));
        if (Subscriptions.Remove(matchId, out var participantId))
            await DisconnectAsync(matchId, participantId);
    }

    private async Task DisconnectAsync(int matchId, int participantId)
    {
        if (presence.Disconnect(matchId, participantId, Context.ConnectionId))
            await Clients.OthersInGroup(RealtimeGroups.Match(matchId))
                .SendAsync("PlayerDisconnected", new { matchId, userId = UserId });
    }

    public override async Task OnConnectedAsync()
    {
        if (string.IsNullOrWhiteSpace(Context.UserIdentifier))
        {
            Context.Abort();
            return;
        }

        Context.Items[SubscriptionsKey] = new Dictionary<int, int>();
        registry.Add(Context.UserIdentifier, Context.ConnectionId);
        await users.UserConnectedAsync(Context.UserIdentifier, Context.ConnectionId, Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.UserIdentifier is { } userId)
        {
            registry.Remove(userId, Context.ConnectionId);
            foreach (var (matchId, participantId) in Subscriptions)
                await DisconnectAsync(matchId, participantId);
            await users.UserDisconnectedAsync(userId, Context.ConnectionId);
        }
        await base.OnDisconnectedAsync(exception);
    }
}
