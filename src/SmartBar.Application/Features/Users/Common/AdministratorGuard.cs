using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.Features.Users.Common;

public static class AdministratorGuard
{
    public static async Task EnsureAnotherActiveAdministratorAsync(IApplicationDbContext context, Guid userId, CancellationToken cancellationToken)
    {
        var others = await context.Users.CountAsync(
            u => u.Id != userId && u.IsActive && (u.Roles & UserRoles.Administrator) == UserRoles.Administrator,
            cancellationToken);

        if (others == 0)
            throw new BuisnessRuleException("At least one active administrator must remain.");
    }
}
