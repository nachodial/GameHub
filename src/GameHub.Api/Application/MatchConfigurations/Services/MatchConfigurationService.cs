namespace GameHub.Application.MatchConfigurations.Services;

using GameHub.Application.Common.Extensions;
using GameHub.Application.Common.Models;
using GameHub.Application.Configuration.Validators;
using GameHub.Application.MatchConfigurations.DTOs;
using GameHub.Application.MatchConfigurations.Queries;
using GameHub.Domain.Entities;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

public class MatchConfigurationService(AppDbContext context, ConfigurationValueValidatorFactory validatorFactory)
{
    private readonly AppDbContext _context = context;
    private readonly ConfigurationValueValidatorFactory _validatorFactory = validatorFactory;

    /// <summary>
    /// Listado paginado. Orden de aplicación: filtros → orden
    /// → conteo → paginado → includes → mapeo.
    /// </summary>
    public async Task<IResult> Index(PageRequest page, MatchConfigurationFilter filter, CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .ApplyFilter(filter);

        if (!query.TryApplySort(page.Sort, MatchConfigurationQuery.Sort, out var ordered, out var error))
            return Results.BadRequest(new { error });

        var result = await ordered.ToPagedAsync(page.Page, page.PageSize, ct);

        return Results.Ok(result.Map(ToResponse));
    }

    public async Task<IResult> Show(int id)
    {
        var item = await Query().AsNoTracking().FirstOrDefaultAsync(mc => mc.Id == id);
        return item is null ? Results.NotFound() : Results.Ok(ToResponse(item));
    }

    public async Task<IResult> Create(CreateMatchConfigurationRequest request)
    {
        var error = await Validate(request.MatchId, request.GameConfigurationId, request.Value);
        if (error is not null)
            return Results.BadRequest(new { error });

        if (await Exists(request.MatchId, request.GameConfigurationId))
            return Results.Conflict("La partida ya tiene esa configuración.");

        var item = new MatchConfiguration
        {
            MatchId = request.MatchId,
            GameConfigurationId = request.GameConfigurationId,
            Value = request.Value
        };

        _context.MatchConfigurations.Add(item);
        await _context.SaveChangesAsync();
        await Load(item);

        return Results.Created($"/api/match-configurations/{item.Id}", ToResponse(item));
    }

    public async Task<IResult> Replace(int id, ReplaceMatchConfigurationRequest request)
    {
        var item = await Query().FirstOrDefaultAsync(mc => mc.Id == id);
        if (item is null)
            return Results.NotFound();

        var error = await Validate(request.MatchId, request.GameConfigurationId, request.Value);
        if (error is not null)
            return Results.BadRequest(new { error });

        if (await Exists(request.MatchId, request.GameConfigurationId, id))
            return Results.Conflict("La partida ya tiene esa configuración.");

        item.MatchId = request.MatchId;
        item.GameConfigurationId = request.GameConfigurationId;
        item.Value = request.Value;

        await _context.SaveChangesAsync();
        await Load(item);
        return Results.Ok(ToResponse(item));
    }

    public async Task<IResult> Update(int id, UpdateMatchConfigurationRequest request)
    {
        var item = await Query().FirstOrDefaultAsync(mc => mc.Id == id);
        if (item is null)
            return Results.NotFound();

        var nextMatchId = request.MatchId ?? item.MatchId;
        var nextGameConfigurationId = request.GameConfigurationId ?? item.GameConfigurationId;
        var nextValue = request.Value ?? item.Value;

        var error = await Validate(nextMatchId, nextGameConfigurationId, nextValue);
        if (error is not null)
            return Results.BadRequest(new { error });

        if (await Exists(nextMatchId, nextGameConfigurationId, id))
            return Results.Conflict("La partida ya tiene esa configuración.");

        item.MatchId = nextMatchId;
        item.GameConfigurationId = nextGameConfigurationId;
        item.Value = nextValue;

        await _context.SaveChangesAsync();
        await Load(item);
        return Results.Ok(ToResponse(item));
    }

    public async Task<IResult> Delete(int id)
    {
        var item = await _context.MatchConfigurations.FindAsync(id);
        if (item is null)
            return Results.NotFound();

        _context.MatchConfigurations.Remove(item);
        await _context.SaveChangesAsync();
        return Results.NoContent();
    }

    private IQueryable<MatchConfiguration> Query()
        => _context.MatchConfigurations
            .Include(mc => mc.GameConfiguration)
            .ThenInclude(gc => gc.Configuration)
            .ThenInclude(c => c.Options);

    private async Task<string?> Validate(int matchId, int gameConfigurationId, string value)
    {
        var match = await _context.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == matchId);
        if (match is null)
            return "La partida no existe.";

        var gameConfiguration = await _context.GameConfigurations
            .Include(gc => gc.Configuration)
            .ThenInclude(c => c.Options)
            .FirstOrDefaultAsync(gc => gc.Id == gameConfigurationId);

        if (gameConfiguration is null)
            return "La configuración de juego no existe.";

        if (gameConfiguration.GameId != match.GameId)
            return "La configuración no pertenece al juego de la partida.";

        var validator = _validatorFactory.Get(gameConfiguration.Configuration.DataType);
        return validator.IsValid(gameConfiguration.Configuration, value, out var error) ? null : error;
    }

    private Task<bool> Exists(int matchId, int gameConfigurationId, int? excludedId = null)
        => _context.MatchConfigurations.AnyAsync(mc =>
            mc.MatchId == matchId &&
            mc.GameConfigurationId == gameConfigurationId &&
            (excludedId == null || mc.Id != excludedId.Value));

    private async Task Load(MatchConfiguration item)
    {
        await _context.Entry(item).Reference(mc => mc.GameConfiguration).Query()
            .Include(gc => gc.Configuration)
            .ThenInclude(c => c.Options)
            .LoadAsync();
    }

    private static MatchConfigurationDetailsResponse ToResponse(MatchConfiguration item)
        => new(
            item.Id,
            item.MatchId,
            item.GameConfigurationId,
            item.GameConfiguration.ConfigId,
            item.GameConfiguration.Configuration.Name,
            item.Value);
}
