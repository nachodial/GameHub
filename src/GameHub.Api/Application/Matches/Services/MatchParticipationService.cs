using System;
using System.Reflection.PortableExecutable;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GameHub.Application.Common.Interfaces;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Mappers;
using GameHub.Application.Matches.Queries;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace GameHub.Application.Matches.Services;

public class MatchParticipationService(AppDbContext context, IRealtimeNotifier realtime)
{
    private readonly AppDbContext _context = context;
    private readonly IRealtimeNotifier _realtime = realtime;

    public async Task<IResult> Join(int matchId, JoinMatchRequest request, ClaimsPrincipal principal)
    {
        var userId = principal.GetUserId();
        var match = await _context.Matches
            .WithDetails()
            .WithGame()
            .FirstOrDefaultAsync(m => m.Id == matchId);

        if (!CanJoinMatch(match, userId, request, out IResult failResult))
            return failResult;

        if (match!.Visibility == MatchVisibility.Private && !PasswordMatches(match, request))
        {
            return Results.Unauthorized();
        }

        var user = await _context.HubUsers.FindAsync(userId);
        if (user is null)
            return Results.Unauthorized();

        //ya se sabe que no es null por CanJoinMatch
        match!.Participants.Add(new Participant
        {
            UserId = userId,
            User = user,
            Seat = request.Seat,
            Type = request.Type
        });

        await _context.SaveChangesAsync();
        await NotifyUpdatedAsync(match);
        return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: true));
    }

    //TODO: Recordar implementar en el front -> el link del front debe permitir iniciar sesión o iniciar como anónimo en el mismo flujo
    //De esa forma el usuario que creó la partida puede compartirlo por cualquier medio y a usuarios sin cuenta
    public async Task<IResult> JoinByCode(string joinCode, JoinMatchRequest request, ClaimsPrincipal principal)
    {
        var userId = principal.GetUserId();

        // Buscamos la partida directamente por el JoinCode del link
        var match = await _context.Matches
            .WithDetails()
            .WithGame()
            .FirstOrDefaultAsync(m => m.JoinCode == joinCode);

        if (match is null)
            return Results.NotFound(new { error = "El enlace de invitación es inválido o la partida ya no existe." });

        // El link es idempotente: si el usuario ya está dentro, lo llevamos a la sala.
        if (match.Participants.Any(p => p.UserId == userId))
            return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: true));

        if (!CanJoinMatch(match, userId, request, out IResult failResult))
            return failResult;

        var user = await _context.HubUsers.FindAsync(userId);
        if (user is null)
            return Results.Unauthorized();

        match.Participants.Add(new Participant
        {
            UserId = userId,
            User = user,
            Seat = request.Seat,
            Type = request.Type
        });

        await _context.SaveChangesAsync();
        await NotifyUpdatedAsync(match);
        return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: true));
    }

    public async Task<IResult> Leave(int matchId, ClaimsPrincipal principal)
    {
        var userId = principal.GetUserId();
        var match = await _context.Matches
            .WithDetails()
            .FirstOrDefaultAsync(m => m.Id == matchId);

        if (match is null)
            return Results.NotFound();

        var participant = match.Participants.FirstOrDefault(p => p.UserId == userId);
        if (participant is null)
            return Results.NotFound();

        if (match.OwnerId == participant.Id)
            match.OwnerId = null;

        _context.Participants.Remove(participant);
        await _context.SaveChangesAsync();
        await NotifyUpdatedAsync(match);
        return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: false));
    }

    private Task NotifyUpdatedAsync(Match match)
        => _realtime.SendToMatchAsync(match.Id, "MatchUpdated", new { matchId = match.Id });

    private bool CanJoinMatch(Match? match, int userId, JoinMatchRequest request, out IResult failResult)
    {
        failResult = Results.Empty;

        if (match is null)
        {
            failResult = Results.NotFound();
            return false;
        }

        if (match.Status is MatchStatus.Finished or MatchStatus.Canceled)
        {
            failResult = Results.BadRequest(new { error = "No se puede entrar a una partida finalizada o cancelada." });
            return false;
        }

        if (request.Type == ParticipantType.Player && match.Status != MatchStatus.Pending)
        {
            failResult = Results.BadRequest(new { error = "No se puede entrar como jugador a una partida iniciada." });
            return false;
        }

        if (match.Participants.Any(p => p.UserId == userId))
        {
            failResult = Results.Conflict(new { error = "El usuario ya participa en la partida." });
            return false;
        }

        // TODO: validar el asiento de forma atómica al persistir para evitar carreras entre joins.
        int? seat = request.Type == ParticipantType.Player ? request.Seat ?? NextAvailableSeat(match) : null;
        if (seat.HasValue)
        {
            if (seat < 0 || (match.Game.MaxPlayers != null && seat > match.Game.MaxPlayers))
            {
                failResult = Results.Conflict(new { error = "Asiento fuera de los limites." });
                return false;
            }

            if (match.Participants.Any(p => p.Seat == seat.Value))
            {
                failResult = Results.Conflict(new { error = "El seat ya está ocupado." });
                return false;
            }
        }


        if (request.Type == ParticipantType.Player && match.Game.MaxPlayers.HasValue)
        {
            var players = match.Participants.Count(p => p.Type == ParticipantType.Player);
            if (players >= match.Game.MaxPlayers.Value)
            {
                failResult = Results.BadRequest(new { error = "La partida no tiene seats disponibles." });
                return false;
            }
        }

        return true;
    }

    private static bool PasswordMatches(Match match, JoinMatchRequest request)
    {
        var passwordMatches = match.PasswordHash is null || (request.Password is not null && Hash(request.Password) == match.PasswordHash);
        return passwordMatches;
    }

    private static int NextAvailableSeat(Match match)
    {
        var occupied = match.Participants
            .Where(p => p.Type == ParticipantType.Player && p.Seat.HasValue)
            .Select(p => p.Seat!.Value)
            .ToHashSet();

        var seat = 1;
        while (occupied.Contains(seat))
            seat++;

        return seat;
    }

    private static string Hash(string value)
        => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
