using System.Security.Claims;
using WL.Authentication.Models.DTOs;

namespace WL.Authentication.Services.Interface;

public interface ISocialAuthService
{
    SocialLoginRequest ExtractSocialLoginRequest(ClaimsPrincipal principal, string provider, string? subdomain = null);
}
