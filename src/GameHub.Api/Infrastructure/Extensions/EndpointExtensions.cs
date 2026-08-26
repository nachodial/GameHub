using GameHub.Api.Auth;
using GameHub.Api.Configurations;
using GameHub.Api.GameConfigurations;
using GameHub.Api.Games;
using GameHub.Api.MatchConfigurations;
using GameHub.Api.Matches;
using GameHub.Api.Participants;

namespace GameHub.Infrastructure.Extensions;

public static class EndpointExtensions
{
    public static WebApplication MapEndpoints(this WebApplication app)
    {
        app.MapAuthEndpoints();
        app.MapConfigurationEndpoints();
        app.MapGameEndpoints();
        app.MapGameConfigurationEndpoints();
        app.MapMatchEndpoints();
        app.MapMatchConfigurationEndpoints();
        app.MapParticipantEndpoints();

        return app;
    }
}