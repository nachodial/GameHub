namespace GameHub.Application.Common.interfaces;

public interface ICacheService
{
    Task<T?> GetTAsync<T>(string key);
    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null);
    Task RemoveAsync(string key);
    Task<IEnumerable<string>> GetKeysAsync(string pattern);
}