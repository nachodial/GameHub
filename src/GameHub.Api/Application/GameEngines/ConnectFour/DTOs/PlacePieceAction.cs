namespace GameHub.Application.GameEngines.ConnectFour.DTOs;

using System.Text.Json.Serialization;

/// <summary>
/// Acción de soltar una ficha. `column` es obligatorio y indexa de 0 a 6.
/// </summary>
public sealed record PlacePieceAction
{
    [JsonRequired]
    public int Column { get; init; }
}
