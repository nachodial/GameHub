namespace GameHub.Application.GameConfigurations.Services;

using GameHub.Application.Common.Extensions;
using GameHub.Application.Common.Models;
using GameHub.Application.GameConfigurations.DTOs;
using GameHub.Application.GameConfigurations.Queries;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

public class GameConfigurationService(AppDbContext context)
{
    private readonly AppDbContext _context = context;

    /// <summary>
    /// Listado paginado. Orden de aplicación: filtros → orden
    /// → conteo → paginado → includes → mapeo.
    /// </summary>
    public async Task<IResult> Index(PageRequest page, GameConfigurationFilter filter, CancellationToken ct = default)
    {
        var query = Query()
            .AsNoTracking()
            .ApplyFilter(filter);

        if (!query.TryApplySort(page.Sort, GameConfigurationQuery.Sort, out var ordered, out var error))
            return Results.BadRequest(new { error });

        var result = await ordered.ToPagedAsync(page.Page, page.PageSize, ct);

        return Results.Ok(result.Map(ToResponse));
    }

    public async Task<IResult> Show(int id)
    {
        var item = await Query().AsNoTracking().FirstOrDefaultAsync(gc => gc.Id == id);
        return item is null ? Results.NotFound() : Results.Ok(ToResponse(item));
    }

    public async Task<IResult> Create(CreateGameConfigurationRequest request)
    {
        var error = await Validate(request.GameId, request.ConfigId);
        if (error is not null)
            return Results.BadRequest(new { error });

        if (await Exists(request.GameId, request.ConfigId))
            return Results.Conflict("El juego ya tiene esa configuración.");

        var item = new GameConfiguration { GameId = request.GameId, ConfigId = request.ConfigId };
        _context.GameConfigurations.Add(item);
        await _context.SaveChangesAsync();
        await Load(item);

        return Results.Created($"/api/game-configurations/{item.Id}", ToResponse(item));
    }

    public async Task<IResult> Replace(int id, ReplaceGameConfigurationRequest request)
    {
        var item = await Query().FirstOrDefaultAsync(gc => gc.Id == id);
        if (item is null)
            return Results.NotFound();

        var error = await Validate(request.GameId, request.ConfigId);
        if (error is not null)
            return Results.BadRequest(new { error });

        if (await Exists(request.GameId, request.ConfigId, id))
            return Results.Conflict("El juego ya tiene esa configuración.");

        item.GameId = request.GameId;
        item.ConfigId = request.ConfigId;
        await _context.SaveChangesAsync();
        await Load(item);

        return Results.Ok(ToResponse(item));
    }

    public async Task<IResult> Update(int id, UpdateGameConfigurationRequest request)
    {
        var item = await Query().FirstOrDefaultAsync(gc => gc.Id == id);
        if (item is null)
            return Results.NotFound();

        var nextGameId = request.GameId ?? item.GameId;
        var nextConfigId = request.ConfigId ?? item.ConfigId;

        var error = await Validate(nextGameId, nextConfigId);
        if (error is not null)
            return Results.BadRequest(new { error });

        if (await Exists(nextGameId, nextConfigId, id))
            return Results.Conflict("El juego ya tiene esa configuración.");

        item.GameId = nextGameId;
        item.ConfigId = nextConfigId;
        await _context.SaveChangesAsync();
        await Load(item);

        return Results.Ok(ToResponse(item));
    }

    public async Task<IResult> Delete(int id)
    {
        var item = await _context.GameConfigurations.FindAsync(id);
        if (item is null)
            return Results.NotFound();

        _context.GameConfigurations.Remove(item);
        await _context.SaveChangesAsync();
        return Results.NoContent();
    }

    private IQueryable<GameConfiguration> Query()
        => _context.GameConfigurations
            .Include(gc => gc.Game)
            .Include(gc => gc.Configuration);

    private async Task<string?> Validate(int gameId, int configId)
    {
        if (!await _context.Games.AnyAsync(g => g.Id == gameId))
            return "El juego no existe.";

        if (!await _context.Configurations.AnyAsync(c => c.Id == configId && c.Scope == ConfigurationScope.Match))
            return "La configuración no existe o no es de partida.";

        return null;
    }

    private Task<bool> Exists(int gameId, int configId, int? excludedId = null)
        => _context.GameConfigurations.AnyAsync(gc =>
            gc.GameId == gameId &&
            gc.ConfigId == configId &&
            (excludedId == null || gc.Id != excludedId.Value));

    private async Task Load(GameConfiguration item)
    {
        await _context.Entry(item).Reference(gc => gc.Game).LoadAsync();
        await _context.Entry(item).Reference(gc => gc.Configuration).LoadAsync();
    }

    private static GameConfigurationDetailsResponse ToResponse(GameConfiguration item)
        => new(
            item.Id,
            item.GameId,
            item.Game.Name,
            item.ConfigId,
            item.Configuration.Name,
            item.Configuration.DisplayName);
}
