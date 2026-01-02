using OpenIddict.Abstractions;
using WL.Authentication.Services.Interface;
using StackExchange.Redis;

namespace WL.Authentication.Services.Service;

public class TokenRevocationService : ITokenRevocationService
{
    private readonly IOpenIddictTokenManager _tokenManager;
    private readonly IConnectionMultiplexer _redis;

    public TokenRevocationService(IOpenIddictTokenManager tokenManager, IConnectionMultiplexer redis)
    {
        _tokenManager = tokenManager;
        _redis = redis;
    }

    public async Task RevokeAsync(object tokenEntry)
    {
        // tokenEntry is an OpenIddictTokenDescriptor implementation (token entity)
        // Use token manager to revoke
        await _tokenManager.TryRevokeAsync(tokenEntry);

        // Store a blacklist entry in Redis by token id/reference to quickly check revocation
        var id = await _tokenManager.GetIdAsync(tokenEntry);
        var db = _redis.GetDatabase();
        if (!string.IsNullOrEmpty(id))
        {
            // set key with TTL equal to token lifetime (best-effort)
            await db.StringSetAsync($"revoked_tokens:{id}", "1");
        }
    }

    public async Task<bool> IsRevokedByIdAsync(string id)
    {
        var db = _redis.GetDatabase();
        return await db.KeyExistsAsync($"revoked_tokens:{id}");
    }
}
