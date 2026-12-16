namespace SmartBar.Domain.Features.Users.Enums;

[Flags]
public enum UserRoles
{
    None = 0,
    Administrator = 1,
    Cashier = 2,
    StockManager = 4
}
