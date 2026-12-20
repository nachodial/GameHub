namespace GameHub.Application.Realtime.Contracts;

/// <summary>
/// Catálogo de códigos genéricos de rechazo (`core.*`). Los códigos por juego usan
/// el prefijo del módulo (ej. `connect-four.column_full`) y se definen junto al juego.
/// </summary>
public static class RejectionCodes
{
    public const string MatchNotFound = "core.match_not_found";
    public const string MatchNotInProgress = "core.match_not_in_progress";
    public const string NotParticipant = "core.not_participant";
    public const string PlayerAbandoned = "core.player_abandoned";
    public const string NotPlayer = "core.not_player";
    public const string UnknownAction = "core.unknown_action";
    public const string InvalidPayload = "core.invalid_payload";
    public const string Conflict = "core.conflict";
    public const string GameUnavailable = "core.game_unavailable";
    public const string Internal = "core.internal";
}
