namespace GameHub.Application.GameEngines;

using GameHub.Domain.Matches;

/// <summary>
/// Resultado de una acción sobre el estado del juego. El pipeline traduce cada variante.
/// </summary>
public abstract record GameActionOutcome
{
    /// <summary>La acción no se aplica</summary>
    /// <param name="Code">Código del catálogo (ver <see cref="RejectionCodes"/>).</param>
    /// <param name="Message">Texto de respaldo en español para códigos desconocidos por el frontend.</param>
    public sealed record Rejected(string Code, string Message) : GameActionOutcome;

    /// <summary>
    /// La acción quedó aplicada sobre el estado tracked. El pipeline incrementa la
    /// revisión, guarda y emite el broadcast; <see cref="Result"/> no es nulo solo
    /// cuando la acción terminó la partida.
    /// </summary>
    public sealed record Applied(MatchResult? Result) : GameActionOutcome;
}
