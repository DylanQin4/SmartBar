using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Application.Features.Users.Commands.ResetUserPassword;

public record ResetUserPasswordCommand(Guid Id, string NewPassword) : IRequest, ISensitiveRequest;

public class ResetUserPasswordCommandValidator : AbstractValidator<ResetUserPasswordCommand>
{
    public ResetUserPasswordCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(128);
    }
}

public class ResetUserPasswordCommandHandler(IApplicationDbContext context, IIdentityService identity, ISessionService sessions, ITransactionRunner transaction)
    : IRequestHandler<ResetUserPasswordCommand>
{
    public async Task Handle(ResetUserPasswordCommand request, CancellationToken cancellationToken)
    {
        var exists = await context.Users.AnyAsync(u => u.Id == request.Id, cancellationToken);
        if (!exists)
            throw new SmartBar.Domain.Exceptions.NotFoundException("User", request.Id);

        await transaction.RunAsync(async () =>
        {
            await identity.ResetPasswordAsync(request.Id, request.NewPassword, cancellationToken);
            await sessions.EndAllAsync(request.Id, exceptSessionId: null, cancellationToken);
        }, cancellationToken);
    }
}
