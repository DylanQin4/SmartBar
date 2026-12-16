using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Users.Common;
using SmartBar.Domain.Features.Users.Entities;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.Features.Users.Commands.UpdateUser;

public record UpdateUserCommand(Guid Id, string FirstName, string? LastName, IReadOnlyList<UserRoles> Roles) : IRequest;

public class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(User.NameMaxLength);
        RuleFor(x => x.LastName).MaximumLength(User.NameMaxLength);
        RuleFor(x => x.Roles).NotEmpty();
        RuleForEach(x => x.Roles).IsInEnum();
    }
}

public class UpdateUserCommandHandler(IApplicationDbContext context, ISessionService sessions, IExclusiveLock exclusiveLock)
    : IRequestHandler<UpdateUserCommand>
{
    public Task Handle(UpdateUserCommand request, CancellationToken cancellationToken)
        => exclusiveLock.RunAsync(ExclusiveLockKey.Administrators, async () =>
        {
            var user = await context.Users.SingleOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
            Guard.Against.NotFound(request.Id, user);

            var roles = RoleList.Combine(request.Roles);
            var rolesChanged = roles != user.Roles;
            if (rolesChanged && user.HasRole(UserRoles.Administrator) && !roles.HasFlag(UserRoles.Administrator))
                await AdministratorGuard.EnsureAnotherActiveAdministratorAsync(context, user.Id, cancellationToken);

            user.Rename(request.FirstName, request.LastName);
            user.SetRoles(roles);
            await context.SaveChangesAsync(cancellationToken);

            if (rolesChanged)
                await sessions.EndAllAsync(user.Id, exceptSessionId: null, cancellationToken);
        }, cancellationToken);
}
