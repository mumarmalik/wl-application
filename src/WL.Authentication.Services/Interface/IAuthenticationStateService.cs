using StackExchange.Redis;
using System;

namespace WL.Authentication.Services.Interface;

/// <summary>
/// Manages temporary authentication state during the login process.
/// Used to track OTP verification status before token issuance via OpenIddict.
/// </summary>
public interface IAuthenticationStateService
{
    /// <summary>
    /// Stores that a user has successfully verified OTP for a login attempt.
    /// This state is checked by the OpenIddict token endpoint before issuing tokens.
    /// </summary>
    Task MarkOtpVerifiedAsync(Guid userId, string subdomain, TimeSpan? expiration = null);

    /// <summary>
    /// Checks if a user has completed OTP verification for the current login.
    /// </summary>
    Task<bool> IsOtpVerifiedAsync(Guid userId, string subdomain);

    /// <summary>
    /// Removes the OTP verification state after token has been issued.
    /// </summary>
    Task ClearOtpVerificationAsync(Guid userId, string subdomain);

    /// <summary>
    /// Checks if email has been verified for this user.
    /// Returns true if email is verified in the database.
    /// </summary>
    Task<bool> IsEmailVerifiedAsync(Guid userId);

    /// <summary>
    /// Checks if 2FA is enabled and, if so, whether it has been completed for this login.
    /// </summary>
    Task<(bool Is2faEnabled, bool Is2faVerified)> Check2faStatusAsync(Guid userId, string subdomain);

    /// <summary>
    /// Marks 2FA as verified for this login session.
    /// </summary>
    Task Mark2faVerifiedAsync(Guid userId, string subdomain, TimeSpan? expiration = null);
}
