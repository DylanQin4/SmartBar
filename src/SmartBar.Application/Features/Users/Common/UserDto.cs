using SmartBar.Domain.Features.Users.Entities;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.Features.Users.Common;

public record UserDto(Guid Id, string UserName, string FirstName, string? LastName, IReadOnlyList<UserRoles> Roles, bool IsActive)
{
    public static UserDto From(User user)
        => new(user.Id, user.UserName, user.FirstName, user.LastName, RoleList.From(user.Roles), user.IsActive);
}

public static class RoleList
{
    public static IReadOnlyList<UserRoles> From(UserRoles roles)
        => Enum.GetValues<UserRoles>().Where(r => r != UserRoles.None && roles.HasFlag(r)).ToList();

    public static UserRoles Combine(IEnumerable<UserRoles> roles)
        => roles.Aggregate(UserRoles.None, (all, role) => all | role);
}
