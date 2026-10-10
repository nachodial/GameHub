namespace GameHub.Application.Matches.Services;

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GameHub.Application.Configuration.Validators;
using GameHub.Application.Matches.DTOs;
using GameHub.Application.Matches.Mappers;
using GameHub.Application.Matches.Queries;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

public class MatchService(AppDbContext context, ConfigurationValueValidatorFactory validatorFactory)
{
    private readonly AppDbContext _context = context;
    private readonly ConfigurationValueValidatorFactory _validatorFactory = validatorFactory;

    public async Task<IResult> Index(ClaimsPrincipal principal)
    {
        //TODO: agregar filtrado y ordenado dinámico
        var userId = principal.GetUserId();
        //TODO: cuando se agregue soporte para amistades entre users hay que agregar ese chequeo
        var matches = await _context.Matches
            .WithDetails()
            .AsNoTracking()
            .Where(m => principal.IsAdmin() || m.Visibility != MatchVisibility.Private || m.Participants.Any(p => p.UserId == userId))
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync();

        return Results.Ok(matches.Select(MatchMapper.ToResponse));
    }

    public async Task<IResult> Show(int matchId, ClaimsPrincipal principal)
    {
        var userId = principal.GetUserId();
        var match = await _context.Matches
            .WithDetails()
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == matchId);

        if (match is null)
            return Results.NotFound();

        if (!CanRead(match, userId, principal))
            return Results.Forbid();

        return Results.Ok(MatchMapper.ToResponse(match));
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
            Status = request.Status,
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
        return Results.Created($"/api/matches/{match.Id}", MatchMapper.ToResponse(match));
    }

    public async Task<IResult> CreateCustom(CreateCustomMatchRequest request, ClaimsPrincipal principal)
    {
        var userId = principal.GetUserId();
        var game = await _context.Games.FindAsync(request.GameId);
        if (game is null || game.Hidden)
            return Results.BadRequest(new { error = "El juego no existe." });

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
            PasswordHash = request.Password is null ? null : Hash(request.Password),
            Participants = [participant],
            Configurations = configurations
        };

        _context.Matches.Add(match);
        await _context.SaveChangesAsync();

        match.OwnerId = participant.Id;
        await _context.SaveChangesAsync();

        await LoadDetails(match);
        return Results.Created($"/api/matches/{match.Id}", MatchMapper.ToResponse(match));
    }

    public async Task<IResult> Replace(int matchId, ReplaceMatchRequest request)
    {
        var match = await _context.Matches
            .WithDetails()
            .FirstOrDefaultAsync(m => m.Id == matchId);

        var (validationError, participants, configurations) = await ValidateReplaceRequestAsync(match, request);
        if (validationError is not null)
            return validationError;

        UpdateMatchProperties(match!, request, participants!, configurations!);
        await _context.SaveChangesAsync();

        await LoadDetails(match!);
        return Results.Ok(MatchMapper.ToResponse(match!));
    }

    public async Task<IResult> Update(int matchId, UpdateMatchRequest request)
    {
        var match = await _context.Matches
            .WithDetails()
            .FirstOrDefaultAsync(m => m.Id == matchId);

        if (match is null)
            return Results.NotFound();

        if (request.GameId.HasValue)
        {
            if (!await _context.Games.AnyAsync(g => g.Id == request.GameId.Value))
                return Results.BadRequest(new { error = "El juego no existe." });

            match.GameId = request.GameId.Value;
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

        await _context.SaveChangesAsync();
        return Results.Ok(MatchMapper.ToResponse(match));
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
        await _context.Entry(match).Collection(m => m.Participants).LoadAsync();
        await _context.Entry(match).Collection(m => m.Configurations).Query()
            .Include(mc => mc.GameConfiguration)
            .ThenInclude(gc => gc.Configuration)
            .LoadAsync();
    }

    private static string Hash(string value)
        => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static bool CanRead(Match match, int userId, ClaimsPrincipal principal)
        => principal.IsAdmin() ||
           match.Visibility != MatchVisibility.Private ||
           match.Participants.Any(p => p.UserId == userId);

    private static string GenerateJoinCode() => Guid.NewGuid().ToString("N");
}
