using System.Security.Claims;
using WL.Authentication.Models.DTOs;

namespace WL.Authentication.Services.Interface;

public interface ITokenService
{
    ClaimsPrincipal CreatePrincipal(UserDto user, IEnumerable<string>? scopes = null);
    string GenerateAccessToken(UserDto user, IEnumerable<string>? scopes = null);
}
