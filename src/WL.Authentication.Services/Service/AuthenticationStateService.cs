using StackExchange.Redis;
using WL.Authentication.Services.Interface;
using WL.Authentication.Data.Interface;
using WL.Authentication.Models.Entities;
using Microsoft.Extensions.Logging;

namespace WL.Authentication.Services.Service;

/// <summary>
/// Redis-backed authentication state service.
/// Tracks OTP and 2FA verification status during login to prevent token issuance
/// until all required verification steps are complete.
/// 
/// Key format: auth_state:{userId}:{subdomain}:{type}
/// - type = "otp_verified" | "2fa_verified"
/// TTL = 15 minutes (configurable)
/// </summary>
public class AuthenticationStateService : IAuthenticationStateService
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IRepository<User> _userRepository;
    private readonly ILogger<AuthenticationStateService> _logger;
    private const string OtpVerifiedKey = "otp_verified";
    private const string TwoFaVerifiedKey = "2fa_verified";
    private readonly TimeSpan _defaultExpiration = TimeSpan.FromMinutes(15);

    public AuthenticationStateService(
        IConnectionMultiplexer redis,
        IRepository<User> userRepository,
        ILogger<AuthenticationStateService> logger)
    {
        _redis = redis;
        _userRepository = userRepository;
        _logger = logger;
    }

    public async Task MarkOtpVerifiedAsync(Guid userId, string subdomain, TimeSpan? expiration = null)
    {
        var key = GenerateKey(userId, subdomain, OtpVerifiedKey);
        var db = _redis.GetDatabase();
        var ttl = expiration ?? _defaultExpiration;

        await db.StringSetAsync(key, "true", ttl);
        _logger.LogInformation("OTP verified for user {UserId} on subdomain {Subdomain}. TTL: {Ttl}",
            userId, subdomain, ttl);
    }

    public async Task<bool> IsOtpVerifiedAsync(Guid userId, string subdomain)
    {
        var key = GenerateKey(userId, subdomain, OtpVerifiedKey);
        var db = _redis.GetDatabase();
        var result = await db.StringGetAsync(key);
        return result.HasValue && result.ToString() == "true";
    }

    public async Task ClearOtpVerificationAsync(Guid userId, string subdomain)
    {
        var key = GenerateKey(userId, subdomain, OtpVerifiedKey);
        var db = _redis.GetDatabase();
        await db.KeyDeleteAsync(key);
        _logger.LogInformation("OTP verification cleared for user {UserId} on subdomain {Subdomain}",
            userId, subdomain);
    }

    public async Task<bool> IsEmailVerifiedAsync(Guid userId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            return user?.IsEmailVerified ?? false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking email verification status for user {UserId}", userId);
            return false;
        }
    }

    public async Task<(bool Is2faEnabled, bool Is2faVerified)> Check2faStatusAsync(Guid userId, string subdomain)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            bool is2faEnabled = user?.TwoFactorEnabled ?? false;

            if (!is2faEnabled)
                return (false, true); // 2FA not enabled, so no verification needed

            var key = GenerateKey(userId, subdomain, TwoFaVerifiedKey);
            var db = _redis.GetDatabase();
            var result = await db.StringGetAsync(key);
            bool is2faVerified = result.HasValue && result.ToString() == "true";

            return (is2faEnabled, is2faVerified);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking 2FA status for user {UserId}", userId);
            return (false, false);
        }
    }

    public async Task Mark2faVerifiedAsync(Guid userId, string subdomain, TimeSpan? expiration = null)
    {
        var key = GenerateKey(userId, subdomain, TwoFaVerifiedKey);
        var db = _redis.GetDatabase();
        var ttl = expiration ?? _defaultExpiration;

        await db.StringSetAsync(key, "true", ttl);
        _logger.LogInformation("2FA verified for user {UserId} on subdomain {Subdomain}. TTL: {Ttl}",
            userId, subdomain, ttl);
    }

    private string GenerateKey(Guid userId, string subdomain, string verifyType)
        => $"auth_state:{userId}:{subdomain}:{verifyType}";
}
