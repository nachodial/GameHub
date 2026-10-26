namespace GameHub.Application.Matches.Services;

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GameHub.Application.Common.Extensions;
using GameHub.Application.Common.Interfaces;
using GameHub.Application.Common.Models;
using GameHub.Application.Configuration.Validators;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Mappers;
using GameHub.Application.Matches.Queries;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

public class MatchService(
    AppDbContext context,
    ConfigurationValueValidatorFactory validatorFactory,
    IRealtimeNotifier realtime,
    MatchLifecycleService lifecycle)
{
    private readonly AppDbContext _context = context;
    private readonly ConfigurationValueValidatorFactory _validatorFactory = validatorFactory;
    private readonly IRealtimeNotifier _realtime = realtime;
    private readonly MatchLifecycleService _lifecycle = lifecycle;

    /// <summary>
    /// Listado paginado. Orden de aplicación: filtros → orden → conteo → paginado
    /// → includes → mapeo.
    /// Las partidas privadas también se listan: el password sólo se exige al unirse.
    /// El JoinCode queda oculto para quien no participa.
    /// </summary>
    public async Task<IResult> Index(PageRequest page, MatchFilter filter, ClaimsPrincipal principal, CancellationToken ct = default)
    {
        var userId = principal.GetUserId();
        var isAdmin = principal.IsAdmin();
        //TODO: cuando se agregue soporte para amistades entre users hay que filtrar FriendsOnly
        IQueryable<Match> query = _context.Matches.AsNoTracking();

        query = query.ApplyFilter(filter);
        query = query.ApplySearch(page.Search);

        if (!query.TryApplySort(page.Sort, MatchQuery.Sort, out var ordered, out var error))
            return Results.BadRequest(new { error });

        var result = await ordered
            .WithDetails()
            .WithGame()
            .AsSplitQuery()
            .ToPagedAsync(page.Page, page.PageSize, ct);

        return Results.Ok(result.Map(m =>
            MatchMapper.ToResponse(m, CanSeeJoinCode(m, userId, isAdmin))));
    }

    public async Task<IResult> Show(int matchId, ClaimsPrincipal principal)
    {
        var userId = principal.GetUserId();
        var match = await _context.Matches
            .WithDetails()
            .WithGame()
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == matchId);

        if (match is null)
            return Results.NotFound();

        return Results.Ok(MatchMapper.ToResponse(match, CanSeeJoinCode(match, userId, principal.IsAdmin())));
    }

    public async Task<IResult> Create(CreateMatchRequest request)
    {
        var game = await _context.Games.FindAsync(request.GameId);
        if (game is null)
            return Results.BadRequest(new { error = "El juego no existe." });

        var participants = await BuildParticipants(request.Participants);
        if (participants is null)
            return Results.BadRequest(new { error = "Uno o más usuarios no existen." });

        var configurations = await BuildConfigurations(request.GameId, request.Configurations);
        if (configurations is null)
            return Results.BadRequest(new { error = "Una o más configuraciones no son válidas para el juego." });

        if (request.OwnerUserId.HasValue && participants.All(p => p.UserId != request.OwnerUserId.Value))
            return Results.BadRequest(new { error = "OwnerUserId debe pertenecer a un participante." });

        var match = new Match
        {
            GameId = request.GameId,
            Status = MatchStatus.Pending,
            Visibility = request.Visibility,
            JoinCode = null,
            PasswordHash = request.Password is null ? null : Hash(request.Password),
            Participants = participants,
            Configurations = configurations
        };

        _context.Matches.Add(match);
        await _context.SaveChangesAsync();

        if (request.OwnerUserId.HasValue)
        {
            match.OwnerId = match.Participants.First(p => p.UserId == request.OwnerUserId.Value).Id;
            await _context.SaveChangesAsync();
        }

        await LoadDetails(match);
        return Results.Created($"/api/matches/{match.Id}", MatchMapper.ToResponse(match, includeJoinCode: true));
    }

    public async Task<IResult> CreateCustom(CreateCustomMatchRequest request, ClaimsPrincipal principal)
    {
        var userId = principal.GetUserId();
        var game = await _context.Games.FindAsync(request.GameId);
        if (game is null || game.Hidden)
            return Results.BadRequest(new { error = "El juego no existe." });

        if (request.Seat.HasValue && game.MaxPlayers.HasValue && request.Seat > game.MaxPlayers)
            return Results.BadRequest(new { error = "El asiento elegido no existe para este juego." });

        var configurations = await BuildConfigurations(request.GameId, request.Configurations);
        if (configurations is null)
            return Results.BadRequest(new { error = "Una o más configuraciones no son válidas para el juego." });

        var participant = new Participant
        {
            UserId = userId,
            Seat = request.Seat ?? 1,
            Type = ParticipantType.Player
        };

        var match = new Match
        {
            GameId = request.GameId,
            Status = MatchStatus.Pending,
            Visibility = request.Visibility,
            JoinCode = GenerateJoinCode(),
            PasswordHash = request.Visibility == MatchVisibility.Private && request.Password is not null
                ? Hash(request.Password)
                : null,
            Participants = [participant],
            Configurations = configurations
        };

        _context.Matches.Add(match);
        await _context.SaveChangesAsync();

        match.OwnerId = participant.Id;
        await _context.SaveChangesAsync();

        await LoadDetails(match);
        return Results.Created($"/api/matches/{match.Id}", MatchMapper.ToResponse(match, includeJoinCode: true));
    }

    public async Task<IResult> Replace(int matchId, ReplaceMatchRequest request)
    {
        var match = await _context.Matches
            .WithDetails()
            .WithGame()
            .FirstOrDefaultAsync(m => m.Id == matchId);

        var (validationError, participants, configurations) = await ValidateReplaceRequestAsync(match, request);
        if (validationError is not null)
            return validationError;

        var previousStatus = match!.Status;
        UpdateMatchProperties(match, request, participants!, configurations!);

        var startError = await PrepareStartIfTransitionAsync(match, previousStatus);
        if (startError is not null)
            return startError;

        await _context.SaveChangesAsync();
        await NotifyStatusChangeAsync(match, previousStatus);

        await LoadDetails(match);
        return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: true));
    }

    public async Task<IResult> Update(int matchId, UpdateMatchRequest request)
    {
        var match = await _context.Matches
            .WithDetails()
            .WithGame()
            .FirstOrDefaultAsync(m => m.Id == matchId);

        if (match is null)
            return Results.NotFound();

        var previousStatus = match.Status;

        if (request.GameId.HasValue)
        {
            var game = await _context.Games.FindAsync(request.GameId.Value);
            if (game is null)
                return Results.BadRequest(new { error = "El juego no existe." });

            match.GameId = request.GameId.Value;
            match.Game = game; // PrepareStartAsync usa la navegación, no el GameId nuevo
        }

        if (request.Status.HasValue) match.Status = request.Status.Value;
        if (request.Visibility.HasValue) match.Visibility = request.Visibility.Value;
        if (request.JoinCode is not null) match.JoinCode = request.JoinCode;
        if (request.Password is not null) match.PasswordHash = Hash(request.Password);
        if (request.EndedAt.HasValue) match.EndedAt = request.EndedAt;

        if (match.Visibility != MatchVisibility.Private)
            match.JoinCode = null;
        else if (string.IsNullOrWhiteSpace(match.JoinCode))
            return Results.BadRequest(new { error = "JoinCode es requerido para partidas privadas." });

        if (request.OwnerUserId.HasValue)
        {
            var owner = match.Participants.FirstOrDefault(p => p.UserId == request.OwnerUserId.Value);
            if (owner is null)
                return Results.BadRequest(new { error = "OwnerUserId debe pertenecer a un participante." });

            match.OwnerId = owner.Id;
        }

        var startError = await PrepareStartIfTransitionAsync(match, previousStatus);
        if (startError is not null)
            return startError;

        await _context.SaveChangesAsync();
        await NotifyStatusChangeAsync(match, previousStatus);
        return Results.Ok(MatchMapper.ToResponse(match, includeJoinCode: true));
    }

    /// <summary>
    /// El cambio a <c>Started</c> es el disparador del estado del juego: prepara la
    /// instancia y asientos en la misma transacción del guardado (PrepareStart no
    /// persiste). Si la partida no puede iniciarse, no se guarda nada.
    /// </summary>
    private async Task<IResult?> PrepareStartIfTransitionAsync(Match match, MatchStatus previousStatus)
    {
        if (previousStatus == MatchStatus.Started || match.Status != MatchStatus.Started)
            return null;

        // La navegación puede quedar señalando al juego anterior (cambio de GameId).
        if (match.Game is null || match.Game.Id != match.GameId)
        {
            var game = await _context.Games.FindAsync(match.GameId);
            if (game is null)
                return Results.BadRequest(new { error = "El juego no existe." });

            match.Game = game;
        }

        return await _lifecycle.PrepareStartAsync(match);
    }

    public async Task<IResult> Delete(int matchId)
    {
        var match = await _context.Matches.FindAsync(matchId);
        if (match is null)
            return Results.NotFound();

        match.OwnerId = null;
        await _context.SaveChangesAsync();

        _context.Matches.Remove(match);
        await _context.SaveChangesAsync();
        await _realtime.SendToMatchAsync(matchId, "MatchCanceled", new { matchId });
        return Results.NoContent();
    }

    private void UpdateMatchProperties(Match match, ReplaceMatchRequest request, List<Participant> participants, List<MatchConfiguration> configurations)
    {
        match.GameId = request.GameId;
        match.Status = request.Status;
        match.Visibility = request.Visibility;
        match.JoinCode = request.Visibility == MatchVisibility.Private ? request.JoinCode : null;
        match.PasswordHash = request.Password is null ? null : Hash(request.Password);
        match.EndedAt = request.EndedAt;

        match.Participants.Clear();
        foreach (var participant in participants)
            match.Participants.Add(participant);

        match.Configurations.Clear();
        foreach (var configuration in configurations)
            match.Configurations.Add(configuration);

        if (request.OwnerUserId.HasValue)
        {
            var owner = match.Participants.First(p => p.UserId == request.OwnerUserId.Value);
            match.Owner = owner;
        }
        else
        {
            match.OwnerId = null;
        }
    }

    private async Task<(IResult? validationError, List<Participant>? Participants, List<MatchConfiguration>? Configurations)> ValidateReplaceRequestAsync(Match? match, ReplaceMatchRequest request)
    {
        if (match is null)
            return (Results.NotFound(), null, null);

        if (!await _context.Games.AnyAsync(g => g.Id == request.GameId))
            return (Results.BadRequest(new { error = "El juego no existe." }), null, null);

        var participants = await BuildParticipants(request.Participants);
        if (participants is null)
            return (Results.BadRequest(new { error = "Uno o más usuarios no existen." }), null, null);

        var configurations = await BuildConfigurations(request.GameId, request.Configurations);
        if (configurations is null)
            return (Results.BadRequest(new { error = "Una o más configuraciones no son válidas para el juego." }), null, null);

        if (request.OwnerUserId.HasValue && participants.All(p => p.UserId != request.OwnerUserId.Value))
            return (Results.BadRequest(new { error = "OwnerUserId debe pertenecer a un participante." }), null, null);

        return (null, participants, configurations);
    }

    private async Task<List<Participant>?> BuildParticipants(IReadOnlyCollection<ParticipantRequest>? requests)
    {
        if (requests is null || requests.Count == 0)
            return [];

        var userIds = requests.Select(p => p.UserId).ToArray();
        var existingUsers = await _context.HubUsers
            .Where(u => userIds.Contains(u.Id))
            .Select(u => u.Id)
            .ToListAsync();

        if (existingUsers.Count != userIds.Length)
            return null;

        return requests.Select(p => new Participant
        {
            UserId = p.UserId,
            Seat = p.Seat,
            Type = p.Type
        }).ToList();
    }

    private async Task<List<MatchConfiguration>?> BuildConfigurations(int gameId, IReadOnlyCollection<MatchConfigurationRequest>? requests)
    {
        if (requests is null || requests.Count == 0)
            return [];

        var ids = requests.Select(c => c.GameConfigurationId).ToArray();
        var gameConfigurations = await _context.GameConfigurations
            .Include(gc => gc.Configuration)
            .ThenInclude(c => c.Options)
            .Where(gc => gc.GameId == gameId && ids.Contains(gc.Id))
            .ToListAsync();

        if (gameConfigurations.Count != ids.Length)
            return null;

        foreach (var request in requests)
        {
            var gameConfiguration = gameConfigurations.First(gc => gc.Id == request.GameConfigurationId);
            var validator = _validatorFactory.Get(gameConfiguration.Configuration.DataType);
            if (!validator.IsValid(gameConfiguration.Configuration, request.Value, out _))
                return null;
        }

        return requests.Select(c => new MatchConfiguration
        {
            GameConfigurationId = c.GameConfigurationId,
            Value = c.Value
        }).ToList();
    }

    private async Task LoadDetails(Match match)
    {
        await _context.Entry(match).Collection(m => m.Participants).Query()
            .Include(p => p.User)
            .LoadAsync();
        await _context.Entry(match).Collection(m => m.Configurations).Query()
            .Include(mc => mc.GameConfiguration)
            .ThenInclude(gc => gc.Configuration)
            .LoadAsync();
    }

    private static string Hash(string value)
        => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <summary>
    /// El JoinCode permite entrar sin password, por eso sólo lo ven participantes y admins.
    /// </summary>
    private static bool CanSeeJoinCode(Match match, int userId, bool isAdmin)
        => isAdmin || match.Participants.Any(p => p.UserId == userId);

    private Task NotifyStatusChangeAsync(Match match, MatchStatus previousStatus)
    {
        if (match.Status == previousStatus)
            return Task.CompletedTask;

        var eventName = match.Status switch
        {
            MatchStatus.Started => "MatchStarted",
            MatchStatus.Canceled => "MatchCanceled",
            _ => "MatchUpdated"
        };

        return _realtime.SendToMatchAsync(match.Id, eventName, new { matchId = match.Id });
    }

    private static string GenerateJoinCode() => Guid.NewGuid().ToString("N");
}
