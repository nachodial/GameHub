using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace GameHub.Presentation.RealTime;

/// <summary>
/// Notificaciones generales, matchmaking y eventos personales
/// </summary>
[Authorize]
public class RealtimeHub : Hub
{
    /*
    Los servicios del backend podrán enviar notificaciones a través de IHubContext<RealtimeHub>.
    No hace falta exponer métodos invocables desde el cliente si toda la comunicación de este canal es del servidor hacia el cliente.
    */
}
