using SmartBar.Domain.Features.Users.Entities;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.Features.Auth.Common;

public record CurrentUserDto(Guid Id, string UserName, string FirstName, string? LastName, IReadOnlyList<UserRoles> Roles)
{
    public static CurrentUserDto From(User user)
        => new(user.Id, user.UserName, user.FirstName, user.LastName,
            Enum.GetValues<UserRoles>().Where(user.HasRole).ToList());
}
