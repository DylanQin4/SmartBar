using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Application.Features.Auth.Commands.ChangeOwnPassword;

public record ChangeOwnPasswordCommand(string CurrentPassword, string NewPassword) : IRequest, ISensitiveRequest;

public class ChangeOwnPasswordCommandValidator : AbstractValidator<ChangeOwnPasswordCommand>
{
    public ChangeOwnPasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(128).NotEqual(x => x.CurrentPassword);
    }
}

public class ChangeOwnPasswordCommandHandler(IUser currentUser, IIdentityService identity, ISessionService sessions)
    : IRequestHandler<ChangeOwnPasswordCommand>
{
    public async Task Handle(ChangeOwnPasswordCommand request, CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(currentUser.Id ?? throw new UnauthorizedAccessException());

        await identity.ChangePasswordAsync(userId, request.CurrentPassword, request.NewPassword, cancellationToken);
        await sessions.EndAllAsync(userId, exceptSessionId: currentUser.SessionId, cancellationToken);
    }
}
