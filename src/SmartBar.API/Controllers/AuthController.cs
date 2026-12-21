using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartBar.API.Services;
using SmartBar.Application.Common.Mediator;
using SmartBar.Application.Features.Auth.Commands.ChangeOwnPassword;
using SmartBar.Application.Features.Auth.Commands.Login;
using SmartBar.Application.Features.Auth.Commands.Logout;
using SmartBar.Application.Features.Auth.Common;
using SmartBar.Application.Features.Auth.Queries.GetCurrentUser;
using SmartBar.Infrastructure.Identity;

namespace SmartBar.API.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(ISender sender) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<ActionResult<CurrentUserDto>> Login(LoginCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        Response.Cookies.Append(SessionToken.CookieName, result.SessionToken, CookieOptions(result.ExpiresAt));
        return Ok(result.User);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await sender.Send(new LogoutCommand(), cancellationToken);
        Response.Cookies.Delete(SessionToken.CookieName, CookieOptions(expiresAt: null));
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserDto>> Me(CancellationToken cancellationToken)
        => Ok(await sender.Send(new GetCurrentUserQuery(), cancellationToken));

    [HttpPost("password")]
    [EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<IActionResult> ChangePassword(ChangeOwnPasswordCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    private static CookieOptions CookieOptions(DateTime? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        IsEssential = true,
        Expires = expiresAt
    };
}
