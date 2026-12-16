namespace SmartBar.Application.Common.Interfaces;

public record StartedSession(Guid Id, string Token, DateTime ExpiresAt);

public interface ISessionService
{
    Task<StartedSession> StartAsync(Guid userId, bool exclusiveCashier, CancellationToken cancellationToken);

    Task EndAsync(Guid sessionId, CancellationToken cancellationToken);

    Task EndAllAsync(Guid userId, Guid? exceptSessionId, CancellationToken cancellationToken);
}
