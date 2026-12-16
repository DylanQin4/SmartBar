using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Users.Common;
using SmartBar.Domain.Exceptions;

namespace SmartBar.Application.Features.Users.Commands.DeactivateUser;

public record DeactivateUserCommand(Guid Id) : IRequest;

public class DeactivateUserCommandHandler(IApplicationDbContext context, ISessionService sessions, IUser currentUser)
    : IRequestHandler<DeactivateUserCommand>
{
    public async Task Handle(DeactivateUserCommand request, CancellationToken cancellationToken)
    {
        if (request.Id.ToString() == currentUser.Id)
            throw new BuisnessRuleException("You cannot deactivate your own account.");

        var user = await context.Users.SingleOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
        Guard.Against.NotFound(request.Id, user);

        if (user.CanApproveSensitiveActions)
            await AdministratorGuard.EnsureAnotherActiveAdministratorAsync(context, user.Id, cancellationToken);

        user.Deactivate();
        await context.SaveChangesAsync(cancellationToken);
        await sessions.EndAllAsync(user.Id, exceptSessionId: null, cancellationToken);
    }
}
