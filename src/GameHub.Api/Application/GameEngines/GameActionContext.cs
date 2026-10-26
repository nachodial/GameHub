namespace GameHub.Application.GameEngines;

using System.Text.Json;
using GameHub.Domain.Entities;

/// <summary>Acción de juego ya resuelta a nivel partida (participante validado).</summary>
public sealed record GameActionContext(
    Match Match,
    Participant Caller,
    string ActionType,
    JsonElement Payload);

/// <summary>Estado del juego en su forma pública, listo para serializar en el DTO.</summary>
/// <param name="State">Payload opaco (ej. <c>ConnectFourStateDto</c>).</param>
/// <param name="ActiveSeats">Asientos con turno activo; vacío al terminar la partida.</param>
public sealed record GameSnapshot(object State, int[] ActiveSeats);
