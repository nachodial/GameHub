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

public class MatchParticipationService(
    AppDbContext context,
    IRealtimeNotifier realtime,
    IMatchGroupManager matchGroupManager,
    MatchLifecycleService lifecycle
)
{
    private readonly AppDbContext _context = context;
    private readonly IRealtimeNotifier _realtime = realtime;
    private readonly IMatchGroupManager _matchGroupManager = matchGroupManager;
    private readonly MatchLifecycleService _lifecycle = lifecycle;

    public async Task<IResult> Join(int matchId, JoinMatchRequest request, ClaimsPrincipal principal)
    {
        var userId = principal.GetUserId();
        var match = await _context.Matches
            .WithDetails()
            .WithGame()
            .FirstOrDefaultAsync(m => m.Id == matchId);

        var seat = ResolveSeat(match, request);
        if (!CanJoinMatch(match, userId, request, seat, out IResult failResult))
            return failResult;

        if (match!.Visibility == MatchVisibility.Private && !PasswordMatches(match, request))
        {
            return Results.Forbid();
        }

        var user = await _context.HubUsers.FindAsync(userId);
        if (user is null)
            return Results.Unauthorized();

        match.Participants.Add(new Participant
        {
            UserId = userId,
            User = user,
            Seat = seat,
            Type = request.Type
        });

        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { error = "El asiento o la partida cambió. Reintentá." });
        }
        await NotifyUpdatedAsync(match);
        return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: true));
    }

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


        var seat = ResolveSeat(match, request);
        if (!CanJoinMatch(match, userId, request, seat, out IResult failResult))
            return failResult;

        var user = await _context.HubUsers.FindAsync(userId);
        if (user is null)
            return Results.Unauthorized();

        match.Participants.Add(new Participant
        {
            UserId = userId,
            User = user,
            Seat = seat,
            Type = request.Type
        });

        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { error = "El asiento o la partida cambió. Reintentá." });
        }
        await NotifyUpdatedAsync(match);
        return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: true));
    }

    /// <summary>
    /// Dejar una partida según su estado:
    /// - `Pending`: se quita al participante; si era dueño, se reasigna o cancela.
    /// - `Started`: es abandono — el participante se conserva y la partida termina con `Abandoned`.
    /// </summary>
    public async Task<IResult> Leave(int matchId, ClaimsPrincipal principal, CancellationToken ct = default)
    {
        var userId = principal.GetUserId();
        var match = await _context.Matches
            .WithDetails()
            .FirstOrDefaultAsync(m => m.Id == matchId, ct);

        if (match is null)
            return Results.NotFound();

        var participant = match.Participants.FirstOrDefault(p => p.UserId == userId);
        if (participant is null)
            return Results.NotFound();

        if (match.Status is MatchStatus.Finished or MatchStatus.Canceled)
            return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: false));

        if (match.Status == MatchStatus.Started)
            return await LeaveStartedMatchAsync(matchId, userId, ct);

        return await LeavePendingMatchAsync(match, participant, userId, ct);
    }

    /// <summary>Abandono: el participante se conserva y la partida se termina.</summary>
    private async Task<IResult> LeaveStartedMatchAsync(int matchId, int userId, CancellationToken ct)
    {
        // En Started no se borra al participante ni se tocan asientos: la partida se
        // cierra con los que quedan. Si el rival movió concurrentemente y perdimos el
        // optimismo, recargamos entidades frescas y reintentamos una vez antes del 409.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var match = await _context.Matches
                .WithDetails()
                .WithGame()
                .FirstOrDefaultAsync(m => m.Id == matchId, ct);

            if (match is null)
                return Results.NotFound();

            var participant = match.Participants.FirstOrDefault(p => p.UserId == userId);
            if (participant is null)
                return Results.NotFound();

            // Terminó entre medias (otro jugador ganó o abandonó primero): no-op con 200.
            if (match.Status != MatchStatus.Started)
                return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: false));

            if (await _lifecycle.ForfeitAsync(match, participant, ct))
            {
                await NotifyUpdatedAsync(match);
                return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: false));
            }
        }

        return Results.Conflict(new { error = "La partida cambió mientras abandonabas. Reintentá." });
    }

    /// <summary>Comportamiento vigente para lobbies pendientes (borrar, reasignar dueño o cancelar).</summary>
    private async Task<IResult> LeavePendingMatchAsync(Match match, Participant participant, int userId, CancellationToken ct)
    {
        if (match.OwnerId == participant.Id)
        {
            var nextParticipantInLine = match.Participants.FirstOrDefault(p => p.Id != participant.Id && p.Type == ParticipantType.Player);
            if (nextParticipantInLine != null)
                match.OwnerId = nextParticipantInLine.Id;
            else
            {
                match.OwnerId = null;
                match.Status = MatchStatus.Canceled;
            }
        }

        _context.Participants.Remove(participant);
        await _context.SaveChangesAsync(ct);

        await _matchGroupManager.RemoveUserFromMatchAsync(userId, match.Id);
        await NotifyUpdatedAsync(match);
        return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: false));
    }

    private Task NotifyUpdatedAsync(Match match)
        => _realtime.SendToMatchAsync(match.Id, "MatchUpdated", new { matchId = match.Id });

    private bool CanJoinMatch(Match? match, int userId, JoinMatchRequest request, int? seat, out IResult failResult)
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

        // los indices de la BD protegen de que dos usuarios intenten entrar al mismo seat.
        if (seat.HasValue)
        {
            if (match.Participants.Any(p => p.Seat == seat.Value))
            {
                failResult = Results.Conflict(new { error = "El seat ya está ocupado." });
                return false;
            }

            if (seat < 1 || (match.Game.MaxPlayers != null && seat > match.Game.MaxPlayers))
            {
                failResult = Results.Conflict(new { error = "Asiento fuera de los limites." });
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

    private static int? ResolveSeat(Match match, JoinMatchRequest request) => request.Type == ParticipantType.Player ? request.Seat ?? NextAvailableSeat(match) : null;

    private static string Hash(string value)
        => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
