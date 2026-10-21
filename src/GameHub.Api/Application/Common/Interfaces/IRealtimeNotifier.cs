
namespace GameHub.Application.Common.Interfaces;

public interface IRealtimeNotifier
{
    Task SendToUserAsync(
        int userId,
        string eventName,
        object payload,
        CancellationToken cancellationToken = default);
}
