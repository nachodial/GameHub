namespace GameHub.Infrastructure.Extensions;

using GameHub.Application.Common.Interfaces;
using GameHub.Infrastructure.Caching;
using StackExchange.Redis;

public static class CacheExtensions
{
    public static IServiceCollection AddCache(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IConnectionMultiplexer>(
            _ => ConnectionMultiplexer.Connect(configuration.GetConnectionString("Redis")!));

        services.AddSingleton<ICacheService, RedisCacheService>();

        return services;
    }
}