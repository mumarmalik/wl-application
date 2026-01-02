using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using WL.Authentication.Models.DTOs;
using WL.Authentication.Services.Interface;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.Extensions.Configuration;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace WL.Authentication.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OAuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<OAuthController> _logger;
    private readonly IConfiguration _config;
    private readonly WL.Authentication.Services.Interface.ITokenService _tokenService;
    private readonly WL.Authentication.Services.Interface.ISocialAuthService _socialAuthService;

    public OAuthController(IAuthService authService, ILogger<OAuthController> logger, IConfiguration config, WL.Authentication.Services.Interface.ITokenService tokenService, WL.Authentication.Services.Interface.ISocialAuthService socialAuthService)
    {
        _authService = authService;
        _logger = logger;
        _config = config;
        _tokenService = tokenService;
        _socialAuthService = socialAuthService;
    }

    [HttpGet("google")]
    public IActionResult GoogleLogin(string subdomain, string returnUrl = "/")
    {
        var properties = new AuthenticationProperties
        {
            RedirectUri = Url.Action(nameof(GoogleCallback), new { subdomain, returnUrl }),
            Items = { { "subdomain", subdomain } }
        };
        return Challenge(properties, "Google");
    }

    [HttpGet("google-callback")]
    public async Task<IActionResult> GoogleCallback(string subdomain, string returnUrl = "/")
    {
        var authenticateResult = await HttpContext.AuthenticateAsync("Google");
        if (!authenticateResult.Succeeded)
            return BadRequest(new { Message = "Google authentication failed" });

        var claims = authenticateResult.Principal!.Claims;
        var email = claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
        var firstName = claims.FirstOrDefault(c => c.Type == ClaimTypes.GivenName)?.Value;
        var lastName = claims.FirstOrDefault(c => c.Type == ClaimTypes.Surname)?.Value;
        var providerId = claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(providerId))
            return BadRequest(new { Message = "Invalid Google response" });

        var request = _socialAuthService.ExtractSocialLoginRequest(authenticateResult.Principal!, "Google", subdomain);
        var result = await _authService.SocialLoginAsync(request);
        if (result.Success && result.User != null)
        {
            // Issue tokens via OpenIddict by creating a ClaimsPrincipal and returning SignIn
            var principal = _tokenService.CreatePrincipal(result.User);
            return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        return BadRequest(result);
    }

    [HttpGet("facebook")]
    public IActionResult FacebookLogin(string subdomain, string returnUrl = "/")
    {
        var properties = new AuthenticationProperties
        {
            RedirectUri = Url.Action(nameof(FacebookCallback), new { subdomain, returnUrl }),
            Items = { { "subdomain", subdomain } }
        };
        return Challenge(properties, "Facebook");
    }

    [HttpGet("facebook-callback")]
    public async Task<IActionResult> FacebookCallback(string subdomain, string returnUrl = "/")
    {
        var authenticateResult = await HttpContext.AuthenticateAsync("Facebook");
        if (!authenticateResult.Succeeded)
            return BadRequest(new { Message = "Facebook authentication failed" });

        var claims = authenticateResult.Principal!.Claims;
        var email = claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
        var name = claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value;
        var providerId = claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(providerId))
            return BadRequest(new { Message = "Invalid Facebook response" });

        var request = _socialAuthService.ExtractSocialLoginRequest(authenticateResult.Principal!, "Facebook", subdomain);
        var result = await _authService.SocialLoginAsync(request);
        if (result.Success && result.User != null)
        {
            var principal = _tokenService.CreatePrincipal(result.User);
            return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        return BadRequest(result);
    }

    [HttpGet("apple")]
    public IActionResult AppleLogin(string subdomain, string returnUrl = "/")
    {
        var properties = new AuthenticationProperties
        {
            RedirectUri = Url.Action(nameof(AppleCallback), new { subdomain, returnUrl }),
            Items = { { "subdomain", subdomain } }
        };
        return Challenge(properties, "Apple");
    }

    [HttpGet("apple-callback")]
    public async Task<IActionResult> AppleCallback(string subdomain, string returnUrl = "/")
    {
        var authenticateResult = await HttpContext.AuthenticateAsync("Apple");
        if (!authenticateResult.Succeeded)
            return BadRequest(new { Message = "Apple authentication failed" });

        var claims = authenticateResult.Principal!.Claims;
        var email = claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
        var providerId = claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(providerId))
            return BadRequest(new { Message = "Invalid Apple response" });

        var request = _socialAuthService.ExtractSocialLoginRequest(authenticateResult.Principal!, "Apple", subdomain);
        var result = await _authService.SocialLoginAsync(request);
        if (result.Success && result.User != null)
        {
            var principal = _tokenService.CreatePrincipal(result.User);
            return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        return BadRequest(result);
    }

    // Token issuance handled by OpenIddict SignIn above
}