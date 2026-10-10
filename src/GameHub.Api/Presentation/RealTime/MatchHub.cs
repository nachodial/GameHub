namespace GameHub.Presentation.RealTime;

using System.Text.Json;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using GameHub.Infrastructure.RealTime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

[Authorize]
public class MatchHub(GameActionDispatcher dispatcher, AppDbContext context) : Hub
{
    private readonly GameActionDispatcher _dispatcher = dispatcher;
    private readonly AppDbContext _context = context;

    public override async Task OnConnectedAsync()
    {
        if (!int.TryParse(Context.GetHttpContext()?.Request.Query["matchId"], out var matchId))
        {
            Context.Abort();
            return;
        }

        var userId = Context.User?.GetUserId();

        var isParticipant = await _context.Participants.AnyAsync(p => p.MatchId == matchId && p.UserId == userId);
        if (!isParticipant)
        {
            Context.Abort();
            return;
        }

        Context.Items["matchId"] = matchId;

        await Groups.AddToGroupAsync(Context.ConnectionId, $"match:{matchId}");
        await base.OnConnectedAsync();
    }

    public async Task SendAction(string actionType, JsonElement payload)
    {
        //verificaciones necesarias antes de cada acción
        var matchId = (int)Context.Items["matchId"]!;
        var match = await _context.Matches
            .Include(m => m.Game)
            .Include(m => m.Participants)
            .FirstOrDefaultAsync(m => m.Id == matchId, Context.ConnectionAborted);

        if (match is null)
        {
            await RejectAsync(Context.ConnectionId, $"No se encontró la partida {matchId}.", Context.ConnectionAborted);
            return;
        }

        if (match.Status != MatchStatus.Started || match.EndedAt != null)
        {
            await RejectAsync(Context.ConnectionId, "La partida no se encuentra en curso.", Context.ConnectionAborted);
            return;
        }

        var callerId = Context.User!.GetUserId();
        if (!match.Participants.Any(p => p.UserId == callerId))
        {
            await RejectAsync(Context.ConnectionId, "No participás de esta partida.", Context.ConnectionAborted);
            return;
        }

        //despachar por handler local o socket externo
        await _dispatcher.HandleActionAsync(match, Context.User!, Context.ConnectionId, actionType, payload, Context.ConnectionAborted);
    }

    //uso Reject para que el cliente reciba un evento al cual reaccionar en vez de una exception
    private Task RejectAsync(string connectionId, string reason, CancellationToken ct)
        => Clients.Client(connectionId).SendAsync("ActionRejected", reason, ct);
}