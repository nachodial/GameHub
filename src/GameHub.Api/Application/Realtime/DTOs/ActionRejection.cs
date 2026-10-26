namespace GameHub.Application.Realtime.DTOs;

/// <summary>
/// Rechazo estructurado de una acción. El frontend traduce por <see cref="Code"/>
/// (catálogo abierto, prefijos `core.*` y `<gameModule>.*`) y usa
/// <see cref="Message"/> solo como texto de respaldo.
/// </summary>
public sealed record ActionRejection(string Code, string Message);
