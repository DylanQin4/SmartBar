using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Users.Enums;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Infrastructure.Identity;

public class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ApplicationDbContext context,
    TimeProvider timeProvider)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Session";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(SessionToken.CookieName, out var token) || string.IsNullOrEmpty(token))
            return AuthenticateResult.NoResult();

        var tokenHash = SessionToken.Hash(token);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var idleSince = now - SessionToken.IdleTimeout;

        var found = await (
                from session in context.UserSessions
                join user in ((IApplicationDbContext)context).Users on session.UserId equals user.Id
                where session.TokenHash == tokenHash
                      && session.EndedAt == null
                      && session.ExpiresAt > now
                      && session.LastSeenAt > idleSince
                      && user.IsActive
                select new { SessionId = session.Id, session.LastSeenAt, UserId = user.Id, user.UserName, user.Roles })
            .AsNoTracking()
            .SingleOrDefaultAsync(Context.RequestAborted);

        if (found is null)
            return AuthenticateResult.Fail("Invalid or expired session.");

        if (now - found.LastSeenAt > SessionToken.LastSeenResolution)
            await context.UserSessions
                .Where(s => s.Id == found.SessionId)
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.LastSeenAt, now), Context.RequestAborted);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, found.UserId.ToString()),
            new(ClaimTypes.Name, found.UserName),
            new(SessionToken.SessionIdClaim, found.SessionId.ToString())
        };
        claims.AddRange(Enum.GetValues<UserRoles>()
            .Where(role => role != UserRoles.None && found.Roles.HasFlag(role))
            .Select(role => new Claim(ClaimTypes.Role, role.ToString())));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }
}
