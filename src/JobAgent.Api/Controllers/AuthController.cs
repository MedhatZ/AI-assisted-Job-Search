using JobAgent.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace JobAgent.Api.Controllers;

[ApiController, Route("api/auth")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    public sealed record LoginRequest(string Email, string Password);

    [AllowAnonymous, EnableRateLimiting("auth"), HttpPost("login")]
    public async Task<ActionResult<LoginResult>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request.Email, request.Password, ct);
        return result.Succeeded ? Ok(result) : Unauthorized(result);
    }

    [AllowAnonymous, HttpGet("bootstrap-status")]
    public async Task<object> BootstrapStatus(CancellationToken ct) => new { hasOwner = await auth.HasOwnerAsync(ct) };

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct) { await auth.LogoutAsync(ct); return NoContent(); }

    [HttpGet("me")]
    public object Me() => new
    {
        email = User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name,
        roles = User.FindAll(ClaimTypes.Role).Select(x => x.Value).ToArray()
    };
}
