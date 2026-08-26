using GameHub.Infrastructure.Transformers;

namespace GameHub.Infrastructure.Extensions;

public static class OpenApiExtensions
{
    public static IServiceCollection SetupOpenApi(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddOpenApi("v1", options => { options.AddDocumentTransformer<BearerSecuritySchemeTransformer>(); });

        return services;
    }
}