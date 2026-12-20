namespace GameHub.Application.Matches.Services;

using GameHub.Application.Common.Extensions;
using GameHub.Application.Common.Models;
using GameHub.Application.Configuration.Validators;
using GameHub.Application.GameEngines;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Mappers;
using GameHub.Application.Matches.Queries;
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
    MatchLifecycleService lifecycle)
{
    public async Task<(PagedResult<MatchResponse>? Page, string? Error)> ListMatchesAsync(
        PageRequest page, MatchFilter filter, int userId, CancellationToken cancellationToken)
    {
        var query = context.Matches.AsNoTracking().ApplyFilter(filter).ApplySearch(page.Search);
        if (!query.TryApplySort(page.Sort, MatchQuery.Sort, out var orderedMatches, out var error))
            return (null, error);

        var matches = await orderedMatches.WithDetails().WithGame().AsSplitQuery()
            .ToPagedAsync(page.Page, page.PageSize, cancellationToken);
        return (matches.Map(match => MatchMapper.ToResponse(match, userId)), null);
    }

    public async Task<MatchOperationResult> GetMatchAsync(int matchId, int userId, CancellationToken cancellationToken)
    {
        var match = await context.Matches.AsNoTracking().WithDetails().WithGame()
            .SingleOrDefaultAsync(item => item.Id == matchId, cancellationToken);

        return match is null
            ? MatchOperationResult.Failure(MatchError.MatchNotFound)
            : MatchOperationResult.FromMatch(match, userId);
    }

    public async Task<MatchOperationResult> CreateCustomMatchAsync(
        CreateCustomMatchRequest request, int userId, CancellationToken cancellationToken)
    {
        if (request.Visibility is not (MatchVisibility.Public or MatchVisibility.Private)
            || (request.Visibility == MatchVisibility.Private && string.IsNullOrWhiteSpace(request.Password)))
            return MatchOperationResult.Failure(MatchError.InvalidSettings);

        var game = await context.Games.FindAsync([request.GameId], cancellationToken);
        if (game is null || game.Hidden || game.HostingMode != GameHostingMode.InProcess
            || game.MinPlayers < 1 || game.MinPlayers > game.MaxPlayers
            || serviceProvider.GetKeyedService<IInternalGame>(game.GameModule) is not { } engine)
            return MatchOperationResult.Failure(MatchError.GameUnavailable);

        if (!engine.SupportsPlayerLimits(game.MinPlayers, game.MaxPlayers))
            return MatchOperationResult.Failure(MatchError.InvalidSettings);

        var creator = await context.HubUsers.FindAsync([userId], cancellationToken);
        if (creator is null)
            return MatchOperationResult.Failure(MatchError.UserNotFound);

        var configurations = await BuildConfigurationsAsync(game.Id, request.Configurations, cancellationToken);
        if (configurations is null)
            return MatchOperationResult.Failure(MatchError.InvalidSettings);

        if (request.Seat is < 1 || request.Seat > game.MaxPlayers)
            return MatchOperationResult.Failure(MatchError.SeatUnavailable);

        var passwordHash = request.Visibility == MatchVisibility.Private
            ? passwordHasher.HashPassword(game, request.Password!)
            : null;
        var match = Match.CreateCustom(game, creator, request.Visibility, request.Seat, passwordHash, configurations);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.Matches.Add(match);
        await context.SaveChangesAsync(cancellationToken);
        match.LinkInitialOwner();
        return await lifecycle.SaveAdmissionAsync(match, userId, transaction, cancellationToken);
    }

    private async Task<List<(GameConfiguration Setting, string Value)>?> BuildConfigurationsAsync(
        int gameId, IReadOnlyCollection<MatchConfigurationRequest>? requests, CancellationToken cancellationToken)
    {
        if (requests is null || requests.Count == 0)
            return [];

        var requestedIds = requests.Select(request => request.GameConfigurationId).ToArray();
        var definitions = await context.GameConfigurations
            .Include(setting => setting.Configuration).ThenInclude(definition => definition.Options)
            .Where(setting => setting.GameId == gameId && requestedIds.Contains(setting.Id)
                && setting.Configuration.Scope == ConfigurationScope.Match)
            .ToDictionaryAsync(setting => setting.Id, cancellationToken);

        if (definitions.Count != requests.Count)
            return null;

        var configurations = new List<(GameConfiguration Setting, string Value)>();
        foreach (var request in requests)
        {
            var setting = definitions[request.GameConfigurationId];
            var validator = validatorFactory.Get(setting.Configuration.DataType);
            if (!validator.IsValid(setting.Configuration, request.Value, out _))
                return null;

            configurations.Add((setting, request.Value));
        }
        return configurations;
    }
}
