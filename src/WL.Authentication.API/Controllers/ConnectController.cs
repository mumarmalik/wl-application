using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using WL.Authentication.Services.Interface;

namespace WL.Authentication.API.Controllers;

[ApiController]
[Route("connect")]
public class ConnectController : ControllerBase
{
    private readonly IOpenIddictTokenManager _tokenManager;
    private readonly ITokenRevocationService _revocationService;
    private readonly ILogger<ConnectController> _logger;

    public ConnectController(IOpenIddictTokenManager tokenManager, ITokenRevocationService revocationService, ILogger<ConnectController> logger)
    {
        _tokenManager = tokenManager;
        _revocationService = revocationService;
        _logger = logger;
    }

    [HttpPost("revocation")]
    [IgnoreAntiforgeryToken]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<IActionResult> Revoke([FromForm] string token, [FromForm(Name = "token_type_hint")] string tokenTypeHint)
    {
        if (string.IsNullOrEmpty(token))
            return BadRequest(new { error = OpenIddictConstants.Errors.InvalidRequest });

        var entry = await _tokenManager.FindByReferenceIdAsync(token) ?? await _tokenManager.FindByIdAsync(token);
        if (entry == null)
        {
            return Ok(); // RFC7009: 200 even if token not found
        }

        await _revocationService.RevokeAsync(entry);
        _logger.LogInformation("Token revoked: {TokenId}", await _tokenManager.GetIdAsync(entry));
        return Ok();
    }

    [HttpPost("introspect")]
    [IgnoreAntiforgeryToken]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<IActionResult> Introspect([FromForm] string token)
    {
        if (string.IsNullOrEmpty(token))
            return BadRequest(new { error = OpenIddictConstants.Errors.InvalidRequest });

        var entry = await _tokenManager.FindByReferenceIdAsync(token) ?? await _tokenManager.FindByIdAsync(token);
        if (entry == null)
            return Ok(new { active = false });

        var status = await _tokenManager.GetStatusAsync(entry);
        var expiration = await _tokenManager.GetExpirationDateAsync(entry);
        var isRejected = string.Equals(status, OpenIddictConstants.Statuses.Rejected, StringComparison.OrdinalIgnoreCase);
        var isExpired = expiration.HasValue && expiration.Value <= DateTimeOffset.UtcNow;

        if (isRejected || isExpired)
            return Ok(new { active = false });

        var applicationId = await _tokenManager.GetApplicationIdAsync(entry);
        var subject = await _tokenManager.GetSubjectAsync(entry);

        long? exp = expiration.HasValue ? expiration.Value.ToUnixTimeSeconds() : (long?)null;

        return Ok(new
        {
            active = true,
            client_id = applicationId,
            username = subject,
            exp = exp
        });
    }
}