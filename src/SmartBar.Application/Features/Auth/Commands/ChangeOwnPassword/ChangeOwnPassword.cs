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

public class ChangeOwnPasswordCommandHandler(IUser currentUser, IIdentityService identity, ISessionService sessions, ITransactionRunner transaction)
    : IRequestHandler<ChangeOwnPasswordCommand>
{
    public async Task Handle(ChangeOwnPasswordCommand request, CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(currentUser.Id ?? throw new UnauthorizedAccessException());

        // Outside the transaction: a wrong current password must keep its failed-attempt count.
        var check = await identity.CheckPasswordAsync(userId, request.CurrentPassword, cancellationToken);
        if (check != PasswordCheck.Success)
            throw new ValidationException([new FluentValidation.Results.ValidationFailure(
                nameof(ChangeOwnPasswordCommand.CurrentPassword),
                check == PasswordCheck.LockedOut
                    ? "Too many failed attempts: the account is temporarily locked."
                    : "Incorrect password.")]);

        await transaction.RunAsync(async () =>
        {
            await identity.SetPasswordAsync(userId, request.NewPassword, cancellationToken);
            await sessions.EndAllAsync(userId, exceptSessionId: currentUser.SessionId, cancellationToken);
        }, cancellationToken);
    }
}
