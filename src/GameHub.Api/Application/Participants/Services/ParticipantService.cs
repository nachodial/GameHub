namespace GameHub.Application.Participants.Services;

using GameHub.Application.Common.Extensions;
using GameHub.Application.Common.Models;
using GameHub.Application.Participants.DTOs;
using GameHub.Application.Participants.Queries;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

public class ParticipantService(AppDbContext context)
{
    private readonly AppDbContext _context = context;

    /// <summary>
    /// Listado paginado. Orden de aplicación: filtros → orden
    /// → conteo → paginado → includes → mapeo.
    /// </summary>
    public async Task<IResult> Index(PageRequest page, ParticipantFilter filter, CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .ApplyFilter(filter);

        if (!query.TryApplySort(page.Sort, ParticipantQuery.Sort, out var ordered, out var error))
            return Results.BadRequest(new { error });

        var result = await ordered.ToPagedAsync(page.Page, page.PageSize, ct);

        return Results.Ok(result.Map(ToResponse));
    }

    public async Task<IResult> Show(int id)
    {
        var participant = await Query().AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        return participant is null ? Results.NotFound() : Results.Ok(ToResponse(participant));
    }

    public async Task<IResult> Create(CreateParticipantRequest request)
    {
        var error = await Validate(request.MatchId, request.UserId, request.Seat, request.Type);
        if (error is not null)
            return Results.BadRequest(new { error });

        var participant = new Participant
        {
            MatchId = request.MatchId,
            UserId = request.UserId,
            Seat = request.Seat,
            Type = request.Type
        };

        _context.Participants.Add(participant);
        await _context.SaveChangesAsync();
        await Load(participant);

        return Results.Created($"/api/participants/{participant.Id}", ToResponse(participant));
    }

    public async Task<IResult> Replace(int id, ReplaceParticipantRequest request)
    {
        var participant = await Query().FirstOrDefaultAsync(p => p.Id == id);
        if (participant is null)
            return Results.NotFound();

        var error = await Validate(request.MatchId, request.UserId, request.Seat, request.Type, id);
        if (error is not null)
            return Results.BadRequest(new { error });

        participant.MatchId = request.MatchId;
        participant.UserId = request.UserId;
        participant.Seat = request.Seat;
        participant.Type = request.Type;

        await _context.SaveChangesAsync();
        await Load(participant);
        return Results.Ok(ToResponse(participant));
    }

    public async Task<IResult> Update(int id, UpdateParticipantRequest request)
    {
        var participant = await Query().FirstOrDefaultAsync(p => p.Id == id);
        if (participant is null)
            return Results.NotFound();

        var nextMatchId = request.MatchId ?? participant.MatchId;
        var nextUserId = request.UserId ?? participant.UserId;
        var nextType = request.Type ?? participant.Type;
        var nextSeat = request.Seat ?? participant.Seat;

        var error = await Validate(nextMatchId, nextUserId, nextSeat, nextType, id);
        if (error is not null)
            return Results.BadRequest(new { error });

        participant.MatchId = nextMatchId;
        participant.UserId = nextUserId;
        participant.Type = nextType;
        participant.Seat = nextType == ParticipantType.Spectator ? null : nextSeat;

        await _context.SaveChangesAsync();
        await Load(participant);
        return Results.Ok(ToResponse(participant));
    }

    public async Task<IResult> Delete(int id)
    {
        var participant = await _context.Participants.FindAsync(id);
        if (participant is null)
            return Results.NotFound();

        var ownedMatches = await _context.Matches.Where(m => m.OwnerId == id).ToListAsync();
        foreach (var match in ownedMatches)
            match.OwnerId = null;

        _context.Participants.Remove(participant);
        await _context.SaveChangesAsync();
        return Results.NoContent();
    }

    private IQueryable<Participant> Query()
        => _context.Participants.Include(p => p.User);

    private async Task<string?> Validate(int matchId, int userId, int? seat, ParticipantType type, int? excludedId = null)
    {
        if (!await _context.Matches.AnyAsync(m => m.Id == matchId))
            return "La partida no existe.";

        if (!await _context.HubUsers.AnyAsync(u => u.Id == userId))
            return "El usuario no existe.";

        if (type == ParticipantType.Player && seat is null)
            return "Seat es requerido para jugadores.";

        if (type == ParticipantType.Spectator && seat is not null)
            return "Seat solo aplica a jugadores.";

        var duplicateUser = await _context.Participants.AnyAsync(p =>
            p.MatchId == matchId &&
            p.UserId == userId &&
            (excludedId == null || p.Id != excludedId.Value));

        if (duplicateUser)
            return "El usuario ya participa en la partida.";

        if (seat.HasValue)
        {
            var duplicateSeat = await _context.Participants.AnyAsync(p =>
                p.MatchId == matchId &&
                p.Seat == seat.Value &&
                (excludedId == null || p.Id != excludedId.Value));

            if (duplicateSeat)
                return "El seat ya está ocupado.";
        }

        return null;
    }

    private async Task Load(Participant participant)
    {
        await _context.Entry(participant).Reference(p => p.User).LoadAsync();
    }

    private static ParticipantDetailsResponse ToResponse(Participant participant)
        => new(
            participant.Id,
            participant.MatchId,
            participant.UserId,
            participant.User.Nickname,
            participant.Seat,
            participant.Type);
}
