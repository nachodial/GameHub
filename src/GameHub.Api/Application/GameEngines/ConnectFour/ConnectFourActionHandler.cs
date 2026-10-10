namespace GameHub.Application.GameEngines.ConnectFour;

using System.Security.Claims;
using System.Text.Json;
using GameHub.Application.Common.Interfaces;
using GameHub.Infrastructure.Data;
using Microsoft.AspNetCore.SignalR;
using GameHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using GameHub.Domain.Enums.Games;
using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Extensions;
using GameHub.Presentation.RealTime;
using GameHub.Presentation.RealTime.Methods;
using GameHub.Application.GameEngines.ConnectFour.Methods;

public class ConnectFourActionHandler(AppDbContext context, IHubContext<MatchHub> hub) : IGameActionHandler
{
    private readonly AppDbContext _context = context;
    private readonly IHubContext<MatchHub> _hub = hub;
    private readonly JsonSerializerOptions _jsonSerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

    public async Task HandleActionAsync(Match match, ClaimsPrincipal caller, string connectionId, string actionType, JsonElement payload, CancellationToken ct)
    {
        switch (actionType)
        {
            case var method when method == ServerMethod.PlacePiece.Value:
                await HandlePlacePieceAsync(match, caller, connectionId, payload, ct);
                break;

            default:
                await _hub.Clients.Client(connectionId).SendAsync(ClientMethod.ActionRejected.Value, $"Acción desconocida: {actionType}", ct);
                break;
        }
    }

    private async Task HandlePlacePieceAsync(Match match, ClaimsPrincipal caller, string connectionId, JsonElement payload, CancellationToken ct)
    {
        var action = payload.Deserialize<PlacePieceAction>(_jsonSerializerOptions)!;
        var state = await _context.ConnectFourInstances.FirstAsync(c => c.MatchId == match.Id, ct);
        var color = ResolveColor(match, caller, ct);

        var result = ConnectFourEngine.TryPlacePiece(state, action.Column, color);

        if (!result.Success)
        {
            await _hub.Clients.Client(connectionId).SendAsync(ClientMethod.ActionRejected.Value, result.Error, ct);
            return;
        }

        if (result.IsGameOver)
        {
            match.Status = MatchStatus.Finished;
            match.EndedAt = DateTime.UtcNow;
        }

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException) //manejar conflicto por concurrencia
        {
            await _hub.Clients.Client(connectionId).SendAsync(ClientMethod.ActionRejected.Value, "Ocurrió un conflicto al guardar, el ya fue modificado de forma inesperada", ct);
            return;
        }

        await _hub.Clients.Group($"match:{match.Id}").SendAsync(ClientMethod.StateUpdated.Value, GameStateUpdatedResponse.FromState(state), ct);

        if (result.IsGameOver)
            await _hub.Clients.Group($"match:{match.Id}").SendAsync(ClientMethod.MatchEnded.Value, new { winner = result.Winner }, ct);
    }

    private static PlayerColor ResolveColor(Match match, ClaimsPrincipal principal, CancellationToken ct)
    {
        var userId = principal.GetUserId();
        var participant = match.Participants.FirstOrDefault(p => p.UserId == userId);

        if (participant == null || participant.Seat == null)
            throw new InvalidOperationException("El usuario no tiene un asiento en esta partida."); //todo: mejorar manejo de errores

        // Invariante: Seat 1 = Red, Seat 2 = Yellow. Si se agregan seats de espectador
        // (Seat sin color asociado), este cast directo deja de ser válido — revisar antes.
        return (PlayerColor)participant.Seat;
    }
}