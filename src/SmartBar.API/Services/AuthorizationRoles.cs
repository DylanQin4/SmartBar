using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.API.Services;

public static class AuthorizationRoles
{
    public const string Administrator = nameof(UserRoles.Administrator);
    public const string Cashiers = $"{nameof(UserRoles.Administrator)},{nameof(UserRoles.Cashier)}";
    public const string StockManagers = $"{nameof(UserRoles.Administrator)},{nameof(UserRoles.StockManager)}";
}
