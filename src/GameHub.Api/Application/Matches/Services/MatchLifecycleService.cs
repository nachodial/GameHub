namespace GameHub.Application.Matches.Services;

using GameHub.Application.GameEngines;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Transiciones de ciclo de vida de la partida que tocan estado de juego
/// </summary>
public class MatchLifecycleService(
    AppDbContext context,
    IServiceProvider serviceProvider,
    IMatchBroadcaster broadcaster)
{
    private readonly AppDbContext _context = context;
    private readonly IServiceProvider _serviceProvider = serviceProvider;
    private readonly IMatchBroadcaster _broadcaster = broadcaster;

    /// <summary>
    /// Valida y prepara el inicio de una partida: asegura asientos de los Player,
    /// crea el estado inicial del juego (solo internos) y marca <c>Started</c> con
    /// <c>Revision = 1</c>. NO persiste ni emite eventos.
    /// Devuelve null si está listo para guardar, o el resultado de error.
    /// </summary>
    public async Task<IResult?> PrepareStartAsync(Match match, CancellationToken ct = default)
    {
        if (match.Status == MatchStatus.Started)
            return Results.Conflict(new { error = "La partida ya está iniciada." });

        if (match.Status != MatchStatus.Pending)
            return Results.BadRequest(new { error = "Solo se pueden iniciar partidas pendientes." });

        var players = match.Participants
            .Where(p => p.Type == ParticipantType.Player)
            .OrderBy(p => p.Seat ?? int.MaxValue)
            .ToList();

        if (players.Count < match.Game.MinPlayers)
            return Results.BadRequest(new { error = $"La partida necesita al menos {match.Game.MinPlayers} jugadores para iniciarse." });

        EnsureSeats(players);

        // Solo los juegos internos crean estado; el servicio externo llena `state` después.
        if (match.Game.HostingMode != GameHostingMode.ExternalService)
        {
            var game = _serviceProvider.GetRequiredKeyedService<IInternalGame>(match.Game.GameModule);
            await game.InitializeAsync(match, ct);
        }

        match.Status = MatchStatus.Started;
        match.Revision = 1;
        return null;
    }

    /// <summary>
    /// Abandono de una partida en curso: el participante se conserva y la partida
    /// termina con <see cref="MatchEndReason.Abandoned"/>, ganadores = asientos de
    /// los Player que quedan. Persiste con control de concurrencia y emite
    /// <c>StateUpdated</c> (envelope final con result) + <c>MatchEnded</c>.
    /// </summary>
    /// <returns>false si otro cambio ganó la carrera de concurrencia (el caller recarga y reintenta).</returns>
    /// @TODO: logica de mierda en esta función
    public async Task<bool> ForfeitAsync(Match match, Participant leaver, CancellationToken ct)
    {
        var winners = match.Participants
            .Where(p => p.Type == ParticipantType.Player && p.Id != leaver.Id && p.Seat is not null)
            .Select(p => p.Seat!.Value)
            .OrderBy(s => s)
            .ToArray();

        MatchLifecycle.ApplyResult(match, new(MatchEndReason.Abandoned, winners));
        match.Revision++;

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Alguien modificó la partida simultáneamente (ej. el rival movió): los
            // datos frescos los recarga el caller antes de reintentar.
            return false;
        }

        await _broadcaster.BroadcastStateAsync(match, ct);
        await _broadcaster.BroadcastEndedAsync(match, ct);
        return true;
    }

    /// <summary>
    /// Asigna asiento a los Player que no tienen (por ejemplo, si el lobby fue creado
    /// desde un flujo administrativo sin asientos).
    /// </summary>
    private static void EnsureSeats(List<Participant> players)
    {
        var occupied = players
            .Where(p => p.Seat is not null)
            .Select(p => p.Seat!.Value)
            .ToHashSet();

        var next = 1;
        foreach (var player in players.Where(p => p.Seat is null))
        {
            while (occupied.Contains(next))
                next++;
            player.Seat = next;
            occupied.Add(next);
        }
    }
}
