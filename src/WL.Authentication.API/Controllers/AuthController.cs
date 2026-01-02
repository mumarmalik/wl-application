using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using WL.Authentication.Models.DTOs;
using WL.Authentication.Services.Interface;
using WL.Authentication.Services.Service;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace WL.Authentication.API.Controllers;

/// <summary>
/// Authentication Controller - Handles user registration, login, OTP, 2FA, and email verification.
/// 
/// IMPORTANT: This controller does NOT issue tokens. Token issuance happens ONLY at /connect/token
/// via the OpenIddict token endpoint. This controller is responsible for:
/// 1. Validating user credentials
/// 2. Triggering OTP/2FA challenges
/// 3. Verifying OTP/2FA/email
/// 4. Marking verification state in cache (for token endpoint to check)
/// 
/// The /connect/token endpoint (OpenIddict) will check the verification state before issuing tokens.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<AuthController> _logger;
    private readonly IAuthenticationStateService _authStateService;

    public AuthController(
        IAuthService authService,
        ILogger<AuthController> logger,
        IAuthenticationStateService authStateService)
    {
        _authService = authService;
        _logger = logger;
        _authStateService = authStateService;
    }

    /// <summary>
    /// Register a new user account.
    /// After registration, user must verify email and complete OTP before login.
    /// </summary>
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _authService.RegisterAsync(request);
        if (result.Success)
        {
            return Ok(new
            {
                success = true,
                message = "Registration successful. Please verify your email.",
                userId = result.User?.Id
            });
        }

        return BadRequest(result);
    }

    /// <summary>
    /// Login step 1: Validate credentials and trigger OTP if needed.
    /// 
    /// Process:
    /// 1. Validate email/phone and password
    /// 2. Check if email is verified (required)
    /// 3. If 2FA enabled, trigger 2FA challenge
    /// 4. If OTP required by policy, trigger OTP
    /// 5. Return status indicating next required step
    /// 
    /// User must then complete OTP/2FA verification and call /connect/token
    /// with grant_type=password to receive access token.
    /// </summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _authService.LoginAsync(request);

        // Login failed - return 401
        if (!result.Success || result.User == null)
            return Unauthorized(new { message = result.Message ?? "Invalid credentials" });

        var userId = result.User.Id;
        var subdomain = request.Subdomain;

        // Check email verification
        bool isEmailVerified = await _authStateService.IsEmailVerifiedAsync(userId);
        if (!isEmailVerified)
        {
            _logger.LogWarning("User {UserId} attempted login but email not verified", userId);
            return BadRequest(new
            {
                success = false,
                message = "Email not verified. Please verify your email before logging in.",
                requiresEmailVerification = true
            });
        }

        // Check 2FA status
        var (is2faEnabled, is2faVerified) = await _authStateService.Check2faStatusAsync(userId, subdomain);
        if (is2faEnabled && !is2faVerified)
        {
            _logger.LogInformation("User {UserId} requires 2FA verification", userId);
            return Ok(new
            {
                success = true,
                message = "2FA verification required",
                requires2fa = true,
                userId = userId,
                email = result.User.Email
            });
        }

        // Check if OTP verification is required (could be policy-based or always for this app)
        // For now, we'll require OTP for all logins as a security measure
        _logger.LogInformation("User {UserId} credentials valid, triggering OTP", userId);

        // Trigger OTP send
        var otpSent = await _authService.SendOtpAsync(result.User.Email!, "Login", userId);
        if (!otpSent)
        {
            _logger.LogError("Failed to send OTP for user {UserId}", userId);
            return StatusCode(500, new { message = "Failed to send verification code. Please try again." });
        }

        // Return success with instruction to verify OTP
        return Ok(new
        {
            success = true,
            message = "Verification code sent to your email. Please verify to complete login.",
            requiresOtp = true,
            userId = userId,
            email = result.User.Email
        });
    }

    /// <summary>
    /// Verify OTP step 2 in login process.
    /// 
    /// After receiving OTP, user submits it here. If valid:
    /// 1. Mark OTP as verified in cache (15 min TTL)
    /// 2. Return success
    /// 3. User then calls /connect/token with grant_type=password
    /// 
    /// The OpenIddict token endpoint will check this cache before issuing token.
    /// </summary>
    [HttpPost("verify-otp")]
    public async Task<IActionResult> VerifyOtp([FromBody] VerifyOtpRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var result = await _authService.VerifyOtpAsync(request);
        if (!result.Success)
            return BadRequest(result);

        // OTP is valid - mark it verified in cache so token endpoint can check it
        if (result.User != null)
        {
            await _authStateService.MarkOtpVerifiedAsync(result.User.Id, request.Subdomain);
            _logger.LogInformation("OTP verified for user {UserId}. Token endpoint can now issue tokens.", result.User.Id);
        }

        return Ok(new
        {
            success = true,
            message = "Verification successful. You can now obtain an access token.",
            userId = result.User?.Id,
            nextStep = "POST /connect/token with grant_type=password"
        });
    }

    /// <summary>
    /// Resend OTP code if user didn't receive it.
    /// </summary>
    [HttpPost("resend-otp")]
    public async Task<IActionResult> ResendOtp([FromBody] ResendOtpRequest request)
    {
        var success = await _authService.SendOtpAsync(request.Identifier, request.Purpose);
        return success
            ? Ok(new { Message = "OTP sent successfully" })
            : BadRequest(new { Message = "Failed to send OTP" });
    }

    /// <summary>
    /// Logout endpoint - stateless JWT implementation.
    /// Client is responsible for discarding the token.
    /// </summary>
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        // Stateless JWT - instruct client to discard token
        // Optionally: could blacklist token in Redis if needed
        return Ok(new { Message = "Logged out (client should discard token)" });
    }

    /// <summary>
    /// Request password reset - sends reset code to email.
    /// </summary>
    [HttpPost("request-password-reset")]
    public async Task<IActionResult> RequestPasswordReset([FromBody] RequestPasswordReset request)
    {
        await _authService.RequestPasswordResetAsync(request.Email, request.Subdomain);
        return Ok(new { Message = "If the email exists, a reset code has been sent" });
    }

    /// <summary>
    /// Reset password with reset code.
    /// </summary>
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        var result = await _authService.ResetPasswordAsync(request);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>
    /// Enable 2FA for authenticated user.
    /// Requires valid access token.
    /// </summary>
    [HttpPost("enable-2fa")]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<IActionResult> Enable2FA()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var success = await _authService.Enable2FAAsync(Guid.Parse(userId));
        return success ? Ok(new { Message = "2FA enabled" }) : BadRequest(new { Message = "Failed to enable 2FA" });
    }

    /// <summary>
    /// Disable 2FA for authenticated user.
    /// Requires valid access token.
    /// </summary>
    [HttpPost("disable-2fa")]
    [Microsoft.AspNetCore.Authorization.Authorize]
    public async Task<IActionResult> Disable2FA()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var success = await _authService.Disable2FAAsync(Guid.Parse(userId));
        return success ? Ok(new { Message = "2FA disabled" }) : BadRequest(new { Message = "Failed to disable 2FA" });
    }
}


// DTOs moved to WL.Authentication.Models/DTOs