
namespace GameHub.Application.Common.Interfaces;

public interface IRealtimeNotifier
{
    Task SendToUserAsync(
        int userId,
        string eventName,
        object payload,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Envía un evento a los clientes conectados a la sala de espera de una partida.
    /// </summary>
    Task SendToMatchAsync(
        int matchId,
        string eventName,
        object payload,
        CancellationToken cancellationToken = default);
}
