namespace GameHub.Tests.Unit;

using GameHub.Presentation.Api.MatchConfigurations;
using GameHub.Presentation.Api.Matches;
using GameHub.Presentation.Api.Participants;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

public class MatchEndpointTests
{
    [Fact]
    public async Task MapMatchEndpoints_OnlyExposesExplicitWrites()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddApplicationServices();
        await using var application = builder.Build();
        application.MapMatchEndpoints();
        application.MapParticipantEndpoints();
        application.MapMatchConfigurationEndpoints();

        var routes = ((IEndpointRouteBuilder)application).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .SelectMany(route => route.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods
                .Select(method => $"{method} {route.RoutePattern.RawText}"))
            .Where(route => !route.StartsWith("GET "))
            .Order()
            .ToArray();

        string[] expected =
        [
            "POST /api/matches/custom",
            "POST /api/matches/{matchId:int}/join",
            "POST /api/matches/join-by-code/{joinCode}",
            "DELETE /api/matches/{matchId:int}/leave",
            "POST /api/matches/{matchId:int}/start",
            "POST /api/matches/{matchId:int}/cancel"
        ];
        Assert.Equal(expected.Order(), routes);
    }
}
