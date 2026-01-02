using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Server;
using System.Security.Claims;
using WL.Authentication.Services.Interface;
using WL.Authentication.Services.Service;
using WL.Authentication.Models.DTOs;

namespace WL.Authentication.API.Controllers;

/// <summary>
/// OpenIddict Token Endpoint Controller
/// 
/// This is the ONLY endpoint that issues access tokens.
/// Implements OAuth2 password grant flow with support for:
/// - Username/password authentication
/// - OTP verification requirement
/// - 2FA verification requirement
/// - Email verification requirement
/// - Multi-tenant support (subdomain parameter)
/// - Refresh tokens (offline_access scope)
/// 
/// Security:
/// - Tokens are issued ONLY after all verification steps are complete
/// - Verification state is checked via IAuthenticationStateService
/// - JWT tokens include standard OIDC claims (sub, email, name, roles)
/// - Tokens are stateless and signed with secure key
/// </summary>
[ApiController]
[Route("connect")]
public class TokenController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<TokenController> _logger;
    private readonly IAuthenticationStateService _authStateService;
    private readonly ITokenService _tokenService;

    public TokenController(
        IAuthService authService,
        ILogger<TokenController> logger,
        IAuthenticationStateService authStateService,
        ITokenService tokenService)
    {
        _authService = authService;
        _logger = logger;
        _authStateService = authStateService;
        _tokenService = tokenService;
    }

    /// <summary>
    /// OAuth2 Token Endpoint - Issues access and refresh tokens.
    /// </summary>
    [HttpPost("token")]
    [IgnoreAntiforgeryToken]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<IActionResult> Exchange([FromForm] string grant_type, [FromForm] string username, [FromForm] string password, [FromForm] string subdomain)
    {
        _logger.LogInformation("Token endpoint called with grant type: {GrantType}", grant_type);

        // Only support password grant for API clients
        if (grant_type == OpenIddictConstants.GrantTypes.Password)
        {
            return await HandlePasswordGrant(username, password, subdomain);
        }

        _logger.LogWarning("Unsupported grant type: {GrantType}", grant_type);
        return BadRequest(new
        {
            error = OpenIddictConstants.Errors.UnsupportedGrantType,
            error_description = "Only password grant is supported for API clients"
        });
    }

    private async Task<IActionResult> HandlePasswordGrant(string username, string password, string subdomain)
    {
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            _logger.LogWarning("Missing username or password in token request");
            return BadRequest(new
            {
                error = OpenIddictConstants.Errors.InvalidRequest,
                error_description = "Missing username or password"
            });
        }

        if (string.IsNullOrEmpty(subdomain))
        {
            _logger.LogWarning("Missing subdomain in token request");
            return BadRequest(new
            {
                error = OpenIddictConstants.Errors.InvalidRequest,
                error_description = "Missing subdomain parameter"
            });
        }

        var loginRequest = new WL.Authentication.Models.DTOs.LoginRequest
        {
            Identifier = username,
            Password = password,
            Subdomain = subdomain
        };

        var loginResult = await _authService.LoginAsync(loginRequest);
        if (!loginResult.Success || loginResult.User == null)
        {
            _logger.LogWarning("Invalid credentials for user: {Username}", username);
            return Unauthorized(new
            {
                error = OpenIddictConstants.Errors.InvalidGrant,
                error_description = "Invalid credentials"
            });
        }

        var userId = loginResult.User.Id;

        bool isEmailVerified = await _authStateService.IsEmailVerifiedAsync(userId);
        if (!isEmailVerified)
        {
            _logger.LogWarning("User {UserId} attempted token issuance but email not verified", userId);
            return BadRequest(new
            {
                error = "email_not_verified",
                error_description = "Email must be verified before token issuance"
            });
        }

        bool isOtpVerified = await _authStateService.IsOtpVerifiedAsync(userId, subdomain);
        if (!isOtpVerified)
        {
            _logger.LogWarning("User {UserId} attempted token without OTP verification", userId);
            return BadRequest(new
            {
                error = "otp_not_verified",
                error_description = "OTP verification required before token issuance. Call POST /api/auth/login then POST /api/auth/verify-otp"
            });
        }

        var twoFaStatus = await _authStateService.Check2faStatusAsync(userId, subdomain);
        if (twoFaStatus.Is2faEnabled && !twoFaStatus.Is2faVerified)
        {
            _logger.LogWarning("User {UserId} attempted token without 2FA verification", userId);
            return BadRequest(new
            {
                error = "2fa_not_verified",
                error_description = "2FA verification required before token issuance"
            });
        }

        var principal = _tokenService.CreatePrincipal(loginResult.User);

        _logger.LogInformation("User {UserId} passed all verification checks. Issuing token.", userId);

        await _authStateService.ClearOtpVerificationAsync(userId, subdomain);

        return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }
}
