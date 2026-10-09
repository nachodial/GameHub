namespace GameHub.Infrastructure.RealTime;

using System.Security.Claims;
using System.Text.Json;
using GameHub.Application.Common.Interfaces;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using GameHub.Infrastructure.GameConnection;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

public class GameActionDispatcher(IServiceProvider serviceProvider, AppDbContext context, ForwardingActionHandler forwarder, IHubContext<MatchHub> hub)
{
    private readonly IServiceProvider _serviceProvider = serviceProvider;
    private readonly AppDbContext _context = context;
    private readonly ForwardingActionHandler _forwarder = forwarder;
    private readonly IHubContext<MatchHub> _hub = hub;

    public async Task HandleActionAsync(int matchId, ClaimsPrincipal principal, string connectionId, string actionType, JsonElement payload, CancellationToken ct)
    {
        var match = await _context.Matches
            .Include(m => m.Game)
            .Include(m => m.Participants)
            .FirstOrDefaultAsync(m => m.Id == matchId, ct);

        if (match is null)
        {
            await RejectAsync(connectionId, $"No se encontró la partida {matchId}.", ct);
            return;
        }

        if (match.Status != MatchStatus.Started || match.EndedAt != null)
        {
            await RejectAsync(connectionId, "La partida no se encuentra en curso.", ct);
            return;
        }

        var callerId = principal.GetUserId();
        if (!match.Participants.Any(p => p.UserId == callerId))
        {
            await RejectAsync(connectionId, "No participás de esta partida.", ct);
            return;
        }

        IGameActionHandler handler = match.Game.HostingMode == GameHostingMode.ExternalService
            ? _forwarder
            : _serviceProvider.GetKeyedService<IGameActionHandler>(match.Game.GameModule)
                ?? throw new NotSupportedException($"No hay handler interno registrado para '{match.Game.GameModule}'.");

        await handler.HandleActionAsync(match, principal, connectionId, actionType, payload, ct);
    }

    //uso Reject para que el cliente reciba un evento al cual reaccionar en vez de una exception
    private Task RejectAsync(string connectionId, string reason, CancellationToken ct)
        => _hub.Clients.Client(connectionId).SendAsync("ActionRejected", reason, ct);
}
