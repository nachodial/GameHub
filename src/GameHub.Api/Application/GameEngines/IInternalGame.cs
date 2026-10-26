namespace GameHub.Application.GameEngines;

using System.Text.Json;
using GameHub.Domain.Entities;

/// <summary>
/// Contrato de un juego interno (que corre dentro de la API). Se registra
/// <b>keyed</b> por <c>Game.GameModule</c> y lo consume <c>GameActionPipeline</c>.
/// Nota: <c>IGameActionHandler</c> queda reservado para el forwarder de juegos de
/// servicio externo; los juegos internos nunca lo implementan.
/// </summary>
public interface IInternalGame
{
    /// <summary>
    /// Crea el estado inicial del juego. NO llama a <c>SaveChanges()</c>.
    /// </summary>
    Task InitializeAsync(Match match, CancellationToken ct);

    /// <summary>
    /// Valida y aplica una acción sobre el estado tracked por EF. 
    /// NO persiste ni emite: el pipeline guarda y hace broadcast después.
    /// </summary>
    Task<GameActionOutcome> HandleActionAsync(GameActionContext ctx, CancellationToken ct);

    /// <summary>
    /// Estado actual en su forma pública. Debe usar entidades ya tracked cuando
    /// existan (primero <c>FindAsync</c>) para que snapshot y broadcast compartan
    /// la misma fuente de verdad.
    /// </summary>
    Task<GameSnapshot?> GetSnapshotAsync(Match match, CancellationToken ct);
}
