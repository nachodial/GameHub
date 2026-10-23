using GameHub.Presentation.Api.Auth;
using GameHub.Presentation.Api.Configurations;
using GameHub.Presentation.Api.GameConfigurations;
using GameHub.Presentation.Api.Games;
using GameHub.Presentation.Api.MatchConfigurations;
using GameHub.Presentation.Api.Matches;
using GameHub.Presentation.Api.Participants;
using GameHub.Presentation.Api.Users;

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
        app.MapUserEndpoints();

        return app;
    }
}