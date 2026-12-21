using System.Text.RegularExpressions;
using SmartBar.Domain.Common;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Domain.Features.Users.Entities;

public partial class User : AggregateRoot
{
    public const int UserNameMaxLength = 50;
    public const int NameMaxLength = 100;
    private const UserRoles AllRoles = UserRoles.Administrator | UserRoles.Cashier | UserRoles.StockManager;

    public string UserName { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string? LastName { get; private set; }
    public UserRoles Roles { get; private set; }
    public bool IsActive { get; private set; }

    public bool IsCashierOnly => Roles == UserRoles.Cashier;
    public bool CanApproveSensitiveActions => IsActive && HasRole(UserRoles.Administrator);

    private User() { }

    public static User Create(string userName, string firstName, string? lastName, UserRoles roles)
    {
        var normalized = NormalizeUserName(userName);
        if (!UserNamePattern().IsMatch(normalized))
            throw new BuisnessRuleException(
                $"User name must be 3 to {UserNameMaxLength} characters: letters, digits, '.', '_' or '-'.");

        var user = new User { Id = Guid.NewGuid(), UserName = normalized, IsActive = true };
        user.Rename(firstName, lastName);
        user.SetRoles(roles);
        return user;
    }

    public static string NormalizeUserName(string userName) => userName.Trim().ToLowerInvariant();

    public bool HasRole(UserRoles role) => role != UserRoles.None && (Roles & role) == role;

    public void Rename(string firstName, string? lastName)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            throw new BuisnessRuleException("First name is required.");

        FirstName = Limit(firstName.Trim(), nameof(FirstName));
        LastName = string.IsNullOrWhiteSpace(lastName) ? null : Limit(lastName.Trim(), nameof(LastName));
    }

    public void SetRoles(UserRoles roles)
    {
        if (roles == UserRoles.None || (roles & ~AllRoles) != 0)
            throw new BuisnessRuleException("A user needs at least one valid role.");

        var isAdministrator = (roles & UserRoles.Administrator) != 0;
        if ((roles & UserRoles.Cashier) != 0 && roles != UserRoles.Cashier && !isAdministrator)
            throw new BuisnessRuleException("A cashier cannot have another role unless they are an administrator.");

        Roles = roles;
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    private static string Limit(string value, string field)
        => value.Length <= NameMaxLength
            ? value
            : throw new BuisnessRuleException($"{field} cannot exceed {NameMaxLength} characters.");

    [GeneratedRegex("^[a-z0-9._-]{3,50}$")]
    private static partial Regex UserNamePattern();
}
