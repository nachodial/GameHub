namespace GameHub.Infrastructure.Caching;

using System.Text.Json;
using GameHub.Application.Common.interfaces;
using StackExchange.Redis;

public sealed class RedisCacheService(IConnectionMultiplexer redis) : ICacheService
{
    private readonly IDatabase _db = redis.GetDatabase();
    private const string Prefix = "GameHub:";

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<T?> GetTAsync<T>(string key)
    {
        var value = await _db.StringGetAsync(Prefix + key);
        return value.IsNullOrEmpty ? default : JsonSerializer.Deserialize<T>((string)value!, _jsonOptions);
    }

    public async Task RemoveAsync(string key)
    {
        await _db.KeyDeleteAsync(key);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, _jsonOptions);
        await _db.StringSetAsync(Prefix + key, bytes, expiration ?? TimeSpan.FromMinutes(10));
    }

    public async Task<IEnumerable<string>> GetKeysAsync(string pattern)
    {
        var server = redis.GetServer(redis.GetEndPoints().First());
        var keys = server.KeysAsync(pattern: Prefix + pattern);

        var result = new List<string>();
        await foreach (var key in keys)
            result.Add(key.ToString().Replace(Prefix, ""));

        return result;
    }
}