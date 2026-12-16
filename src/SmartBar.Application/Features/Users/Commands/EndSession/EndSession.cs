using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Application.Features.Users.Commands.EndSession;

public record EndSessionCommand(Guid Id) : IRequest;

public class EndSessionCommandHandler(ISessionService sessions) : IRequestHandler<EndSessionCommand>
{
    public Task Handle(EndSessionCommand request, CancellationToken cancellationToken)
        => sessions.EndAsync(request.Id, cancellationToken);
}
