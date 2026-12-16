using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Application.Features.Users.Commands.ReactivateUser;

public record ReactivateUserCommand(Guid Id) : IRequest;

public class ReactivateUserCommandHandler(IApplicationDbContext context) : IRequestHandler<ReactivateUserCommand>
{
    public async Task Handle(ReactivateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await context.Users.SingleOrDefaultAsync(u => u.Id == request.Id, cancellationToken);
        Guard.Against.NotFound(request.Id, user);

        user.Reactivate();
        await context.SaveChangesAsync(cancellationToken);
    }
}
