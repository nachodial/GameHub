namespace GameHub.Application.GameEngines;

using GameHub.Domain.Matches;
using GameHub.Domain.Entities;

/// <summary>
/// Contrato de un juego interno (que corre dentro de la API). Se registra
/// <b>keyed</b> por <c>Game.GameModule</c> y lo consume <c>GameActionPipeline</c>.
/// Nota: <c>IGameActionHandler</c> queda reservado para el forwarder de juegos de
/// servicio externo; los juegos internos nunca lo implementan.
/// </summary>
public interface IInternalGame
{
    bool SupportsPlayerLimits(int minimum, int? maximum);
    bool HasValidSeats(Match match);

    /// <summary>
    /// Crea el estado inicial del juego. NO llama a <c>SaveChanges()</c>.
    /// </summary>
    Task InitializeAsync(Match match, CancellationToken ct);

    /// <summary>
    /// Valida y aplica una acción sobre el estado tracked por EF. 
    /// NO persiste ni emite: el pipeline guarda y hace broadcast después.
    /// </summary>
    Task<GameActionOutcome> HandleActionAsync(GameActionContext ctx, CancellationToken ct);

    // AbandonedAt ya está asignado. Un resultado nulo mantiene la partida en curso.
    Task<MatchResult?> HandleAbandonmentAsync(Match match, Participant leavingPlayer, CancellationToken cancellationToken);

    /// <summary>
    /// Estado actual en su forma pública. Debe usar entidades ya tracked cuando
    /// existan (primero <c>FindAsync</c>) para que snapshot y broadcast compartan
    /// la misma fuente de verdad.
    /// </summary>
    Task<GameSnapshot?> GetSnapshotAsync(Match match, CancellationToken ct);
}
