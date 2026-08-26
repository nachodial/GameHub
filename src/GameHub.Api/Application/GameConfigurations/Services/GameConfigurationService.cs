namespace GameHub.Application.GameConfigurations.Services;

using GameHub.Application.GameConfigurations.DTOs;
using GameHub.Domain.Entities;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

public class GameConfigurationService
{
    private readonly AppDbContext _context;

    public GameConfigurationService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IResult> Index()
    {
        var items = await Query()
            .AsNoTracking()
            .OrderBy(gc => gc.Game.Name)
            .ThenBy(gc => gc.Configuration.Order)
            .ToListAsync();

        return Results.Ok(items.Select(ToResponse));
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

        if (!await _context.Configurations.AnyAsync(c => c.Id == configId))
            return "La configuración no existe.";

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
