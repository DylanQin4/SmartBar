using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Exceptions;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Infrastructure.Identity;

public class SessionService(ApplicationDbContext context, TimeProvider timeProvider) : ISessionService
{
    private const long CashierLoginLockKey = 0x5B_CA5E;

    public async Task<StartedSession> StartAsync(Guid userId, bool exclusiveCashier, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var token = SessionToken.Generate();
        var session = new UserSession
        {
            Id = Guid.NewGuid(),
            TokenHash = SessionToken.Hash(token),
            UserId = userId,
            IsExclusiveCashier = exclusiveCashier,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now + SessionToken.AbsoluteLifetime
        };

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        if (exclusiveCashier)
        {
            await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({CashierLoginLockKey})", cancellationToken);

            var anotherCashierIsLoggedIn = await Active(now)
                .AnyAsync(s => s.IsExclusiveCashier && s.UserId != userId, cancellationToken);
            if (anotherCashierIsLoggedIn)
                throw new ConflictException("Another cashier is logged in. They must log out, or an administrator must end their session.");
        }

        context.UserSessions.Add(session);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new StartedSession(session.Id, token, session.ExpiresAt);
    }

    public Task EndAsync(Guid sessionId, CancellationToken cancellationToken)
        => End(context.UserSessions.Where(s => s.Id == sessionId), cancellationToken);

    public Task EndAllAsync(Guid userId, Guid? exceptSessionId, CancellationToken cancellationToken)
        => End(context.UserSessions.Where(s => s.UserId == userId && s.Id != exceptSessionId), cancellationToken);

    public async Task<IReadOnlyList<ActiveSession>> ListActiveAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        return await (
                from session in Active(now)
                join user in ((IApplicationDbContext)context).Users on session.UserId equals user.Id
                orderby session.LastSeenAt descending
                select new ActiveSession(session.Id, user.Id, user.UserName, session.CreatedAt, session.LastSeenAt))
            .ToListAsync(cancellationToken);
    }

    private IQueryable<UserSession> Active(DateTime now)
        => context.UserSessions.Where(s =>
            s.EndedAt == null && s.ExpiresAt > now && s.LastSeenAt > now - SessionToken.IdleTimeout);

    private Task End(IQueryable<UserSession> sessions, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        return sessions.Where(s => s.EndedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.EndedAt, now), cancellationToken);
    }
}
