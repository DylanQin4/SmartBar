using System.Security.Claims;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Infrastructure.Identity;

namespace SmartBar.API.Services;

public class CurrentUser(IHttpContextAccessor httpContextAccessor) : IUser
{
    public string? Id => httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);

    public List<string>? Roles => httpContextAccessor.HttpContext?.User?
        .FindAll(ClaimTypes.Role)
        .Select(c => c.Value)
        .ToList();

    public Guid? SessionId => Guid.TryParse(httpContextAccessor.HttpContext?.User?.FindFirstValue(SessionToken.SessionIdClaim), out var id)
        ? id
        : null;
}
