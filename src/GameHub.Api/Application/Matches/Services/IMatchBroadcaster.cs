namespace GameHub.Application.Matches.Services;

using GameHub.Domain.Entities;

/// <summary>
/// Emisión de eventos de juego del <c>MatchHub</c> (grupo `match:{matchId}`).
/// Permite a los servicios de ciclo de vida (ej. abandonos en <c>Leave</c>)
/// notificar a los clientes conectados al hub de juego sin conocer SignalR.
/// </summary>
public interface IMatchBroadcaster
{
    /// <summary>Emite <c>StateUpdated</c> al grupo de la partida.</summary>
    Task BroadcastStateAsync(Match match, CancellationToken ct);

    /// <summary>Emite <c>MatchEnded</c> al grupo si la partida está terminada y tiene motivo.</summary>
    Task BroadcastEndedAsync(Match match, CancellationToken ct);

    /// <summary>Emite <c>ActionRejected</c> solo a la conexión indicada.</summary>
    Task RejectAsync(string connectionId, string code, string message, CancellationToken ct);

    /// <summary>Emite <c>StateUpdated</c> solo a la conexión indicada (snapshot push/pull).</summary>
    Task SendSnapshotToConnectionAsync(int matchId, int userId, string connectionId, CancellationToken ct);
}
