using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Auth.Common;
using SmartBar.Domain.Features.Users.Entities;

namespace SmartBar.Application.Features.Auth.Commands.Login;

public record LoginCommand(string UserName, string Password) : IRequest<LoginResult>, ISensitiveRequest;

public record LoginResult(string SessionToken, DateTime ExpiresAt, CurrentUserDto User);

public class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.UserName).NotEmpty().MaximumLength(User.UserNameMaxLength);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public class LoginCommandHandler(IApplicationDbContext context, IIdentityService identity, ISessionService sessions)
    : IRequestHandler<LoginCommand, LoginResult>
{
    public async Task<LoginResult> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var userName = User.NormalizeUserName(request.UserName);
        var user = await context.Users.AsNoTracking().SingleOrDefaultAsync(u => u.UserName == userName, cancellationToken);

        if (user is null || !user.IsActive)
        {
            await identity.SimulatePasswordCheckAsync(request.Password, cancellationToken);
            throw InvalidCredentials();
        }

        if (await identity.CheckPasswordAsync(user.Id, request.Password, cancellationToken) != PasswordCheck.Success)
            throw InvalidCredentials();

        var session = await sessions.StartAsync(user.Id, exclusiveCashier: user.IsCashierOnly, cancellationToken);
        return new LoginResult(session.Token, session.ExpiresAt, CurrentUserDto.From(user));
    }

    private static UnauthorizedAccessException InvalidCredentials()
        => new("Invalid user name or password, or account temporarily locked.");
}
