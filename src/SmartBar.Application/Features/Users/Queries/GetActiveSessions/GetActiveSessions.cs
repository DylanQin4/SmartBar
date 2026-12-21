using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Application.Features.Users.Queries.GetActiveSessions;

public record GetActiveSessionsQuery : IRequest<IReadOnlyList<ActiveSession>>;

public class GetActiveSessionsQueryHandler(ISessionService sessions) : IRequestHandler<GetActiveSessionsQuery, IReadOnlyList<ActiveSession>>
{
    public Task<IReadOnlyList<ActiveSession>> Handle(GetActiveSessionsQuery request, CancellationToken cancellationToken)
        => sessions.ListActiveAsync(cancellationToken);
}
