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
        var query = _context.MatchConfigurations
            .AsNoTracking()
            .ApplyFilter(filter);

        if (!query.TryApplySort(page.Sort, MatchConfigurationQuery.Sort, out var ordered, out var error))
            return (null, error);

        var result = await ordered.ToPagedAsync(page.Page, page.PageSize, cancellationToken);

        return (result.Map(ToResponse), null);
    }

    public async Task<MatchConfigurationDetailsResponse?> GetMatchConfigurationAsync(int id, CancellationToken cancellationToken)
    {
        var item = await _context.MatchConfigurations.AsNoTracking().FirstOrDefaultAsync(setting => setting.Id == id, cancellationToken);
        return item is null ? null : ToResponse(item);
    }

    private static MatchConfigurationDetailsResponse ToResponse(MatchConfiguration item)
        => new(
            item.Id,
            item.MatchId,
            item.GameConfigurationId,
            item.ConfigId,
            item.Name,
            item.Value,
            item.DisplayName,
            item.DataType,
            item.Order,
            item.OptionName,
            item.OptionDisplayName);
}
