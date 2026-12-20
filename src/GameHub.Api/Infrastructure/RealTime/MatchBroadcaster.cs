namespace GameHub.Infrastructure.RealTime;

using GameHub.Domain.Matches;
using GameHub.Application.GameEngines;
using GameHub.Application.Matches.Services;
using GameHub.Application.Realtime.DTOs;
using GameHub.Application.Realtime.Contracts;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Presentation.RealTime;
using GameHub.Presentation.RealTime.Methods;
using Microsoft.AspNetCore.SignalR;

/// <summary>
/// Arma el DTO de estado de una partida y lo emite por el <c>MatchHub</c>.
/// </summary>
public sealed class MatchBroadcaster(
    IHubContext<MatchHub> hub,
    IServiceProvider serviceProvider) : IMatchBroadcaster
{
    private readonly IHubContext<MatchHub> _hub = hub;
    private readonly IServiceProvider _serviceProvider = serviceProvider;

    /// <summary>
    /// DTO con estado vigente de la partida, o null si aún no hay estado que exponer (partida Pending/cancelada).
    /// </summary>
    public Task<GameStateUpdatedDTO?> BuildMatchStateAsync(Match match, CancellationToken ct)
        => BuildMatchStateAsync(match, _serviceProvider.GetGameEngine(match), ct);

    private static async Task<GameStateUpdatedDTO?> BuildMatchStateAsync(Match match, IInternalGame? game, CancellationToken ct)
    {
        if (game is null || match.Status is MatchStatus.Pending or MatchStatus.Canceled)
            return null;

        var snapshot = await game.GetSnapshotAsync(match, ct);
        if (snapshot is null)
            return null;

        var finished = match.Status == MatchStatus.Finished;
        MatchResult? result = finished && match.EndReason is { } reason
            ? new(reason, match.WinnerSeats)
            : null;

        var abandonedSeats = match.Participants
            .Where(player => player.AbandonedAt.HasValue && player.Seat.HasValue)
            .Select(player => player.Seat!.Value);
        var activeSeats = finished ? [] : snapshot.ActiveSeats.Except(abandonedSeats).ToArray();
        return new(match.Revision, snapshot.State, activeSeats, result);
    }

    public async Task BroadcastStateAsync(Match match, CancellationToken ct)
    {
        var matchState = await BuildMatchStateAsync(match, ct);
        if (matchState is null)
            return;

        await _hub.Clients
            .Group(RealtimeGroups.Match(match.Id))
            .SendAsync(ClientMethod.StateUpdated.Value, matchState, ct);
    }

    public async Task BroadcastEndedAsync(Match match, CancellationToken ct)
    {
        if (match.Status != MatchStatus.Finished || match.EndReason is not { } reason)
            return;

        var result = new MatchResult(reason, match.WinnerSeats);
        await _hub.Clients
            .Group(RealtimeGroups.Match(match.Id))
            .SendAsync(ClientMethod.MatchEnded.Value, result, ct);
    }

    public async Task RejectAsync(string connectionId, string code, string message, CancellationToken ct)
        => await _hub.Clients.Client(connectionId).SendAsync(ClientMethod.ActionRejected.Value, new ActionRejection(code, message), ct);

    public async Task SendSnapshotToConnectionAsync(Match match, string connectionId, CancellationToken ct)
    {
        var game = _serviceProvider.GetGameEngine(match);
        if (game is null)
        {
            await RejectAsync(connectionId, RejectionCodes.GameUnavailable, "La versión del juego no está disponible.", ct);
            return;
        }

        var matchState = await BuildMatchStateAsync(match, game, ct);
        if (matchState is null)
            return;

        await _hub.Clients.Client(connectionId)
            .SendAsync(ClientMethod.StateUpdated.Value, matchState, ct);
    }
}
