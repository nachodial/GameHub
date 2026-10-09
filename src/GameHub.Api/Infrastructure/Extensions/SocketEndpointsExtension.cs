using GameHub.Infrastructure.RealTime;

namespace GameHub.Infrastructure.Extensions;


public static class SocketEndpointsExtension
{
    public static WebApplication MapSocketEndpoints(this WebApplication app)
    {
        app.MapHub<MatchHub>("/hubs/game");

        return app;
    }
}