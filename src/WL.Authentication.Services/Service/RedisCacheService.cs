using StackExchange.Redis;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using WL.Authentication.Services.Interface;


namespace WL.Authentication.Services.Service;

public class RedisCacheService : IRedisCacheService
{
    private readonly IDatabase _db;
    private readonly ILogger<RedisCacheService> _logger;

    public RedisCacheService(IConnectionMultiplexer redis, ILogger<RedisCacheService> logger)
    {
        _db = redis.GetDatabase();
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        try
        {
            var value = await _db.StringGetAsync(key);
            return value.HasValue
    ? JsonSerializer.Deserialize<T>(value.ToString())
    : default;

        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving from Redis: {Key}", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
    {
        try
        {
            var json = JsonSerializer.Serialize(value);
            await _db.StringSetAsync(key, json, expiry);
            _logger.LogDebug("Cached: {Key}", key);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error setting Redis cache: {Key}", key);
        }
    }

    public async Task<bool> RemoveAsync(string key)
    {
        try
        {
            return await _db.KeyDeleteAsync(key);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing from Redis: {Key}", key);
            return false;
        }
    }

    public async Task<bool> ExistsAsync(string key)
    {
        try
        {
            return await _db.KeyExistsAsync(key);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking Redis key: {Key}", key);
            return false;
        }
    }
}