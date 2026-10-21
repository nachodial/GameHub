using GameHub.Presentation.RealTime;

namespace GameHub.Infrastructure.Extensions;


public static class SocketEndpointsExtension
{
    public static WebApplication MapSocketEndpoints(this WebApplication app)
    {
        app.MapHub<RealtimeHub>("/hubs/realtime");
        app.MapHub<MatchHub>("/hubs/game");

        return app;
    }
}