using Microsoft.EntityFrameworkCore;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Infrastructure.Identity;

namespace SmartBar.Application.IntegrationTests.Features.Auth;

[Collection(PostgresCollection.Name)]
public class SessionCleanupTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static UserSession Session(DateTime expiresAt, DateTime? endedAt = null) => new()
    {
        Id = Guid.NewGuid(),
        TokenHash = SessionToken.Hash(SessionToken.Generate()),
        UserId = Guid.NewGuid(),
        CreatedAt = expiresAt - SessionToken.AbsoluteLifetime,
        LastSeenAt = expiresAt - SessionToken.AbsoluteLifetime,
        ExpiresAt = expiresAt,
        EndedAt = endedAt
    };

    [Fact]
    public async Task Purge_DeletesOnlySessionsExpiredBeyondTheRetention()
    {
        var now = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
        var old = Session(now - SessionToken.Retention - TimeSpan.FromMinutes(1));
        var oldLoggedOut = Session(now - SessionToken.Retention - TimeSpan.FromDays(1), endedAt: now - SessionToken.Retention - TimeSpan.FromDays(2));
        var recentlyExpired = Session(now - TimeSpan.FromDays(1));
        var active = Session(now + TimeSpan.FromHours(10));
        using (var ctx = Database.CreateContext())
        {
            ctx.UserSessions.AddRange(old, oldLoggedOut, recentlyExpired, active);
            await ctx.SaveChangesAsync();
        }

        using (var ctx = Database.CreateContext())
            Assert.Equal(2, await SessionCleanupService.PurgeAsync(ctx, now, CancellationToken.None));

        using var check = Database.CreateContext();
        var remaining = await check.UserSessions.Select(s => s.Id).ToListAsync();
        Assert.Equal(new[] { recentlyExpired.Id, active.Id }.Order(), remaining.Order());
    }
}
