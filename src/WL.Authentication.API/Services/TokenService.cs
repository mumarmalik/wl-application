using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using WL.Authentication.Models.DTOs;
using WL.Authentication.Services.Interface;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace WL.Authentication.API.Services;

public class TokenService : ITokenService
{
    private readonly IConfiguration _config;

    public TokenService(IConfiguration config)
    {
        _config = config;
    }

    public ClaimsPrincipal CreatePrincipal(UserDto user, IEnumerable<string>? scopes = null)
    {
        var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        identity.AddClaim(new Claim(OpenIddictConstants.Claims.Subject, user.Id.ToString()));
        identity.AddClaim(new Claim(OpenIddictConstants.Claims.Email, user.Email ?? string.Empty));
        identity.AddClaim(new Claim(OpenIddictConstants.Claims.Name, $"{user.FirstName} {user.LastName}"));

        if (user.Roles != null)
        {
            foreach (var role in user.Roles)
            {
                identity.AddClaim(new Claim(ClaimTypes.Role, role));
            }
        }

        var principal = new ClaimsPrincipal(identity);

        var scopeArray = scopes?.ToArray() ?? new[] { OpenIddictConstants.Scopes.OpenId, OpenIddictConstants.Scopes.Profile, OpenIddictConstants.Scopes.Email };
        principal.SetScopes(scopeArray);

        foreach (var claim in principal.Claims)
        {
            var destinations = new List<string> { OpenIddictConstants.Destinations.AccessToken };
            if (claim.Type == OpenIddictConstants.Claims.Name || claim.Type == OpenIddictConstants.Claims.Email)
                destinations.Add(OpenIddictConstants.Destinations.IdentityToken);
            claim.SetDestinations(destinations.ToArray());
        }

        return principal;
    }

    public string GenerateAccessToken(UserDto user, IEnumerable<string>? scopes = null)
    {
        var jwtKey = _config["Jwt:Key"] ?? "dev_super_secret_key_change_me";
        var jwtIssuer = _config["Jwt:Issuer"] ?? "wl_auth";
        var jwtAudience = _config["Jwt:Audience"] ?? "wl_auth_client";
        var jwtExpirationMinutes = int.TryParse(_config["Jwt:ExpirationMinutes"], out var minutes) ? minutes : 60;

        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.ASCII.GetBytes(jwtKey);

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email ?? string.Empty),
            new Claim(ClaimTypes.Name, $"{user.FirstName} {user.LastName}"),
            new Claim("sub", user.Id.ToString())
        };

        if (user.Roles != null)
        {
            foreach (var role in user.Roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }
        }

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(jwtExpirationMinutes),
            Issuer = jwtIssuer,
            Audience = jwtAudience,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }
}
