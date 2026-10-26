namespace GameHub.Application.GameEngines;

using GameHub.Domain.Enums;

/// <summary>
/// Resultado genérico del fin de partida. Los asientos identifican a los ganadores
/// sin que el cliente conozca el juego específico.
/// </summary>
/// <param name="Reason">Motivo del fin (serializado como número en el contrato).</param>
/// <param name="WinnerSeats">Asientos ganadores; vacío en empate o abandono.</param>
public sealed record MatchResult(MatchEndReason Reason, int[] WinnerSeats);
