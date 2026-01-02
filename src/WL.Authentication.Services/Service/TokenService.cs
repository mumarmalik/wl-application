using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using WL.Authentication.Models.DTOs;
using WL.Authentication.Services.Interface;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace WL.Authentication.Services.Service;

public class TokenService : ITokenService
{
    private readonly IConfiguration _config;

    public TokenService(IConfiguration config)
    {
        _config = config;
    }

    public ClaimsPrincipal CreatePrincipal(UserDto user, IEnumerable<string>? scopes = null)
    {
        var identity = new ClaimsIdentity("Custom");
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()));
        identity.AddClaim(new Claim(ClaimTypes.Email, user.Email ?? string.Empty));
        identity.AddClaim(new Claim(ClaimTypes.Name, $"{user.FirstName} {user.LastName}"));

        if (user.Roles != null)
        {
            foreach (var role in user.Roles)
                identity.AddClaim(new Claim(ClaimTypes.Role, role));
        }

        return new ClaimsPrincipal(identity);
    }

    public string GenerateAccessToken(UserDto user, IEnumerable<string>? scopes = null)
    {
        var jwtKey = _config["Jwt:Key"] ?? "dev_super_secret_key_change_me_this_is_long_enough";
        var jwtIssuer = _config["Jwt:Issuer"] ?? "wl_auth";
        var jwtAudience = _config["Jwt:Audience"] ?? "wl_auth_client";
        var jwtExpirationMinutes = int.TryParse(_config["Jwt:ExpirationMinutes"], out var minutes) ? minutes : 60;

        var tokenHandler = new JwtSecurityTokenHandler();

        // Ensure key is at least 32 bytes (256 bits) for HMAC-SHA256
        var keyBytes = Encoding.UTF8.GetBytes(jwtKey);
        if (keyBytes.Length < 32)
        {
            // Pad the key to 32 bytes if it's too short
            Array.Resize(ref keyBytes, 32);
        }
        var key = keyBytes;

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
