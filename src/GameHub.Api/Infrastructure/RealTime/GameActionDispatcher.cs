namespace GameHub.Infrastructure.RealTime;

using System.Security.Claims;
using System.Text.Json;
using GameHub.Application.Common.Interfaces;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.GameConnection;
using GameHub.Presentation.RealTime;
using Microsoft.AspNetCore.SignalR;

public class GameActionDispatcher(IServiceProvider serviceProvider, ForwardingActionHandler forwarder)
{
    private readonly IServiceProvider _serviceProvider = serviceProvider;
    private readonly ForwardingActionHandler _forwarder = forwarder;

    public async Task HandleActionAsync(Match match, ClaimsPrincipal principal, string connectionId, string actionType, JsonElement payload, CancellationToken ct)
    {
        IGameActionHandler handler = match.Game.HostingMode == GameHostingMode.ExternalService
            ? _forwarder
            : _serviceProvider.GetKeyedService<IGameActionHandler>(match.Game.GameModule)
                ?? throw new NotSupportedException($"No hay handler interno registrado para '{match.Game.GameModule}'.");

        await handler.HandleActionAsync(match, principal, connectionId, actionType, payload, ct);
    }
}
