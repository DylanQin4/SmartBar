using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Application.Features.Auth.Commands.Logout;

public record LogoutCommand : IRequest;

public class LogoutCommandHandler(IUser currentUser, ISessionService sessions) : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.SessionId is { } sessionId)
            await sessions.EndAsync(sessionId, cancellationToken);
    }
}
