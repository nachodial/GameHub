namespace GameHub.Infrastructure.Extensions;

using GameHub.Application.Common.interfaces;
using GameHub.Infrastructure.Caching;
using StackExchange.Redis;

public static class CacheExtensions
{
    public static IServiceCollection AddCache(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IConnectionMultiplexer>(
            ConnectionMultiplexer.Connect(configuration.GetConnectionString("Redis")!));

        services.AddSingleton<ICacheService, RedisCacheService>();

        return services;
    }
}