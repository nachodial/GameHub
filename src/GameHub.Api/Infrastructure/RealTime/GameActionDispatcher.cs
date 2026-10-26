namespace GameHub.Infrastructure.RealTime;

using System.Security.Claims;
using System.Text.Json;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.GameConnection;

/// <summary>
/// Despachador de acciones del <c>MatchHub</c>.
/// </summary>
public class GameActionDispatcher(ForwardingActionHandler forwarder, GameActionPipeline pipeline)
{
    private readonly ForwardingActionHandler _forwarder = forwarder;
    private readonly GameActionPipeline _pipeline = pipeline;

    public async Task HandleActionAsync(Match match, ClaimsPrincipal principal, string connectionId, string actionType, JsonElement payload, CancellationToken ct)
    {
        if (match.Game.HostingMode == GameHostingMode.ExternalService)
        {
            await _forwarder.HandleActionAsync(match, principal, connectionId, actionType, payload, ct);
            return;
        }

        //pipeline para juegos internos en la API
        await _pipeline.ExecuteAsync(match, principal, connectionId, actionType, payload, ct);
    }
}
