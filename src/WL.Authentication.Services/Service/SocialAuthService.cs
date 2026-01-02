using System.Security.Claims;
using WL.Authentication.Models.DTOs;
using WL.Authentication.Services.Interface;

namespace WL.Authentication.Services.Service;

public class SocialAuthService : ISocialAuthService
{
    public SocialLoginRequest ExtractSocialLoginRequest(ClaimsPrincipal principal, string provider, string? subdomain = null)
    {
        var claims = principal.Claims;
        var email = claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
        var firstName = claims.FirstOrDefault(c => c.Type == ClaimTypes.GivenName)?.Value;
        var lastName = claims.FirstOrDefault(c => c.Type == ClaimTypes.Surname)?.Value;
        var name = claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value;
        var providerId = claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;

        // Fallback: if name is provided but given/surname absent, split
        if (string.IsNullOrEmpty(firstName) && !string.IsNullOrEmpty(name))
        {
            var parts = name.Split(' ');
            firstName = parts.FirstOrDefault();
            lastName = parts.Length > 1 ? string.Join(' ', parts.Skip(1)) : null;
        }

        return new SocialLoginRequest
        {
            Provider = provider,
            ProviderId = providerId ?? string.Empty,
            Email = email ?? string.Empty,
            FirstName = firstName ?? string.Empty,
            LastName = lastName,
            Subdomain = subdomain
        };
    }
}
