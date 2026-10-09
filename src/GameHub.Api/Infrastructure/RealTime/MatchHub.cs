namespace GameHub.Infrastructure.RealTime;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using GameHub.Domain.Entities;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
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
        var matchId = (int)Context.Items["matchId"]!;
        await _dispatcher.HandleActionAsync(matchId, Context.User!, Context.ConnectionId, actionType, payload, Context.ConnectionAborted);
    }
}