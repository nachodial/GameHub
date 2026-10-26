namespace GameHub.Application.Realtime.DTOs;

using GameHub.Application.GameEngines;

/// <summary>
/// DTO con el estado de partida: formato idéntico para el snapshot y el broadcast de <c>StateUpdated</c>. <br/>
/// El contenido de <see cref="State"/> es opaco para el cliente: lo define cada juego (ej. <c>ConnectFourStateDto</c>).
/// </summary>
/// <param name="Revision">Versión del estado (<see cref="GameHub.Domain.Entities.Match.Revision"/>).</param>
/// <param name="State">Estado del juego en su forma pública. STJ lo serializa según su tipo en runtime.</param>
/// <param name="ActiveSeats">Asientos con turno activo; vacío si la partida terminó.</param>
/// <param name="Result">No nulo solo en el DTO final (partida terminada).</param>
public sealed record GameStateUpdatedDTO(
    int Revision,
    object State,
    int[] ActiveSeats,
    MatchResult? Result);
