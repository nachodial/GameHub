namespace GameHub.Application.Participants.Services;

using GameHub.Application.Common.Extensions;
using GameHub.Application.Common.Models;
using GameHub.Application.Participants.DTOs;
using GameHub.Application.Participants.Queries;
using GameHub.Domain.Entities;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

public class ParticipantService(AppDbContext context)
{
    private readonly AppDbContext _context = context;

    public async Task<(PagedResult<ParticipantDetailsResponse>? Page, string? Error)> ListParticipantsAsync(
        PageRequest page, ParticipantFilter filter, CancellationToken cancellationToken = default)
    {
        var query = QueryParticipants()
            .AsNoTracking()
            .ApplyFilter(filter);

        if (!query.TryApplySort(page.Sort, ParticipantQuery.Sort, out var ordered, out var error))
            return (null, error);

        var result = await ordered.ToPagedAsync(page.Page, page.PageSize, cancellationToken);

        return (result.Map(ToResponse), null);
    }

    public async Task<ParticipantDetailsResponse?> GetParticipantAsync(int id, CancellationToken cancellationToken)
    {
        var participant = await QueryParticipants().AsNoTracking().FirstOrDefaultAsync(participant => participant.Id == id, cancellationToken);
        return participant is null ? null : ToResponse(participant);
    }

    private IQueryable<Participant> QueryParticipants()
        => _context.Participants.Include(participant => participant.User);

    private static ParticipantDetailsResponse ToResponse(Participant participant)
        => new(
            participant.Id,
            participant.MatchId,
            participant.UserId,
            participant.User.Nickname,
            participant.Seat,
            participant.Type,
            participant.AbandonedAt);
}
