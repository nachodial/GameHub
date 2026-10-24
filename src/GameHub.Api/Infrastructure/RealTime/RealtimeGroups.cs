namespace GameHub.Infrastructure.RealTime;

/// <summary>
/// Nombres de grupos de SignalR compartidos entre los hubs y los notificadores.
/// Los grupos son por hub, así que el mismo nombre puede usarse en RealtimeHub y MatchHub.
/// </summary>
public static class RealtimeGroups
{
    public static string Match(int matchId) => $"match:{matchId}";
}
