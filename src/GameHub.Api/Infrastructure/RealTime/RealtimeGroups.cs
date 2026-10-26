namespace GameHub.Infrastructure.RealTime;

/// <summary>
/// Nombres de grupos de SignalR compartidos entre los hubs y los notificadores.
/// Los grupos son por hub, así que el mismo nombre puede usarse en distintos Hubs.
/// </summary>
public static class RealtimeGroups
{
    /// <summary>
    /// Devuelve: <c>match:{matchId}</c>
    /// </summary>
    /// <param name="matchId"></param>
    /// <returns></returns>
    public static string Match(int matchId) => $"match:{matchId}";
}
