namespace GameHub.Application.Matches.Services;

using GameHub.Application.Common.Extensions;
using GameHub.Application.Common.Models;
using GameHub.Application.Configuration.Validators;
using GameHub.Application.GameEngines;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Mappers;
using GameHub.Application.Matches.Queries;
using GameHub.Application.Realtime;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

public sealed class MatchService(
    AppDbContext context,
    ConfigurationValueValidatorFactory validatorFactory,
    IServiceProvider serviceProvider,
    IPasswordHasher<Game> passwordHasher,
    MatchLifecycleService lifecycle,
    MatchPresence presence)
{
    public async Task<(PagedResult<MatchResponse>? Page, string? Error)> ListMatchesAsync(
        PageRequest page, MatchFilter filter, int userId, CancellationToken cancellationToken)
    {
        var query = context.Matches.AsNoTracking().ApplyFilter(filter).ApplySearch(page.Search);
        if (!query.TryApplySort(page.Sort, MatchQuery.Sort, out var orderedMatches, out var error))
            return (null, error);

        var matches = await orderedMatches.WithDetails().AsSplitQuery()
            .ToPagedAsync(page.Page, page.PageSize, cancellationToken);
        return (matches.Map(match => MatchMapper.ToResponse(match, userId)), null);
    }

    public async Task<MatchOperationResult> GetMatchAsync(int matchId, int userId, CancellationToken cancellationToken)
    {
        var match = await context.Matches.AsNoTracking().WithDetails()
            .SingleOrDefaultAsync(item => item.Id == matchId, cancellationToken);

        return match is null
            ? MatchOperationResult.Failure(MatchError.MatchNotFound)
            : MatchOperationResult.FromMatch(match, userId);
    }

    public async Task<MatchOperationResult> PreviewInvitationAsync(
        string joinCode, int userId, CancellationToken cancellationToken)
    {
        var match = await context.Matches.AsNoTracking().WithDetails().AsSplitQuery()
            .SingleOrDefaultAsync(item => item.JoinCode == joinCode && item.Status == MatchStatus.Pending,
                cancellationToken);

        return match is null
            ? MatchOperationResult.Failure(MatchError.MatchNotFound)
            : new MatchOperationResult(MatchMapper.ToResponse(match, userId) with { JoinCode = null }, null);
    }

    public async Task<MatchReconnectStatus?> GetReconnectStatusAsync(
        int matchId, int userId, CancellationToken cancellationToken)
    {
        var participantId = await context.Participants
            .Where(p => p.MatchId == matchId && p.UserId == userId && p.Type == ParticipantType.Player
                && p.AbandonedAt == null && p.Match.Status == MatchStatus.Started)
            .Select(p => (int?)p.Id)
            .SingleOrDefaultAsync(cancellationToken);

        return participantId is int id ? presence.GetReconnectStatus(matchId, id) : null;
    }

    public async Task<MatchOperationResult> CreateCustomMatchAsync(
        CreateCustomMatchRequest request, int userId, CancellationToken cancellationToken)
    {
        if (request.Visibility is not (MatchVisibility.Public or MatchVisibility.Private)
            || (request.Visibility == MatchVisibility.Private && string.IsNullOrWhiteSpace(request.Password)))
            return MatchOperationResult.Failure(MatchError.InvalidSettings);

        // Leer el juego y sus definiciones en una única sentencia evita mezclar ediciones del catálogo.
        var game = await context.Games
            .Include(item => item.Configurations)
                .ThenInclude(setting => setting.Configuration)
                .ThenInclude(definition => definition.Options)
            .AsSingleQuery()
            .SingleOrDefaultAsync(item => item.Id == request.GameId, cancellationToken);
        if (game is null || game.Hidden || game.HostingMode != GameHostingMode.InProcess
            || game.MinPlayers < 1 || game.MinPlayers > game.MaxPlayers
            || serviceProvider.GetGameEngine(game) is not { } engine)
            return MatchOperationResult.Failure(MatchError.GameUnavailable);

        if (!engine.SupportsPlayerLimits(game.MinPlayers, game.MaxPlayers))
            return MatchOperationResult.Failure(MatchError.InvalidSettings);

        var creator = await context.HubUsers.FindAsync([userId], cancellationToken);
        if (creator is null)
            return MatchOperationResult.Failure(MatchError.UserNotFound);

        var configurations = ResolveConfigurations(game, request.Configurations);
        if (configurations is null)
            return MatchOperationResult.Failure(MatchError.InvalidSettings);

        var passwordHash = request.Visibility == MatchVisibility.Private
            ? passwordHasher.HashPassword(game, request.Password!)
            : null;
        var match = Match.TryCreateCustom(game, creator, engine, request.Visibility, request.Seat, passwordHash, configurations);
        if (match is null)
            return MatchOperationResult.Failure(MatchError.SeatUnavailable);
        if (!engine.SupportsConfiguration(match))
            return MatchOperationResult.Failure(MatchError.InvalidSettings);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.Matches.Add(match);
        await context.SaveChangesAsync(cancellationToken);
        match.LinkInitialOwner();
        return await lifecycle.SaveAdmissionAsync(match, userId, transaction, cancellationToken);
    }

    private List<(GameConfiguration Setting, string Value)>? ResolveConfigurations(
        Game game, IReadOnlyCollection<MatchConfigurationRequest>? requests)
    {
        var supplied = new Dictionary<int, string>();
        foreach (var request in requests ?? [])
        {
            if (string.IsNullOrWhiteSpace(request.Value) || !supplied.TryAdd(request.GameConfigurationId, request.Value))
                return null;
        }

        var configurations = new List<(GameConfiguration Setting, string Value)>();
        foreach (var setting in game.Configurations)
        {
            var definition = setting.Configuration;
            if (definition.Scope != ConfigurationScope.Match)
                return null;

            if (!supplied.Remove(setting.Id, out var value))
                value = definition.DefaultValue;

            if (value is null)
            {
                if (definition.Required)
                    return null;
                continue;
            }

            var validator = validatorFactory.Get(definition.DataType);
            if (string.IsNullOrWhiteSpace(value) || !validator.IsValid(definition, value, out _))
                return null;

            configurations.Add((setting, value));
        }

        // Un identificador sobrante corresponde a otro juego o a una asociación retirada.
        return supplied.Count == 0 ? configurations : null;
    }
}
