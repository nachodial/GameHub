namespace GameHub.Application.MatchConfigurations.Services;

using GameHub.Application.Common.Extensions;
using GameHub.Application.Common.Models;
using GameHub.Application.MatchConfigurations.DTOs;
using GameHub.Application.MatchConfigurations.Queries;
using GameHub.Domain.Entities;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

public class MatchConfigurationService(AppDbContext context)
{
    private readonly AppDbContext _context = context;

    public async Task<(PagedResult<MatchConfigurationDetailsResponse>? Page, string? Error)> ListMatchConfigurationsAsync(
        PageRequest page, MatchConfigurationFilter filter, CancellationToken cancellationToken = default)
    {
        var query = QueryConfigurations()
            .AsNoTracking()
            .ApplyFilter(filter);

        if (!query.TryApplySort(page.Sort, MatchConfigurationQuery.Sort, out var ordered, out var error))
            return (null, error);

        var result = await ordered.ToPagedAsync(page.Page, page.PageSize, cancellationToken);

        return (result.Map(ToResponse), null);
    }

    public async Task<MatchConfigurationDetailsResponse?> GetMatchConfigurationAsync(int id, CancellationToken cancellationToken)
    {
        var item = await QueryConfigurations().AsNoTracking().FirstOrDefaultAsync(setting => setting.Id == id, cancellationToken);
        return item is null ? null : ToResponse(item);
    }

    private IQueryable<MatchConfiguration> QueryConfigurations()
        => _context.MatchConfigurations
            .Include(setting => setting.GameConfiguration)
            .ThenInclude(gameSetting => gameSetting.Configuration)
            .ThenInclude(definition => definition.Options);

    private static MatchConfigurationDetailsResponse ToResponse(MatchConfiguration item)
        => new(
            item.Id,
            item.MatchId,
            item.GameConfigurationId,
            item.GameConfiguration.ConfigId,
            item.GameConfiguration.Configuration.Name,
            item.Value);
}
