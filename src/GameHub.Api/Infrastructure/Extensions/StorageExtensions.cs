namespace GameHub.Infrastructure.Extensions;

using GameHub.Application.Common.Interfaces;
using GameHub.Infrastructure.Services;

public static class StorageExtensions
{
    public static IServiceCollection AddStorage(this IServiceCollection services)
    {
        services.AddScoped<IFileStorageService, LocalFileStorageService>();

        return services;
    }
}
