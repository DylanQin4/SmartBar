using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Infrastructure.Identity;

public class SessionCleanupService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<SessionCleanupService> logger)
    : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    public static Task<int> PurgeAsync(ApplicationDbContext context, DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now - SessionToken.Retention;
        return context.UserSessions.Where(s => s.ExpiresAt < cutoff).ExecuteDeleteAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        try
        {
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var deleted = await PurgeAsync(context, timeProvider.GetUtcNow().UtcDateTime, stoppingToken);
            if (deleted > 0)
                logger.LogInformation("Deleted {Count} sessions that expired more than {Days} days ago.", deleted, SessionToken.Retention.TotalDays);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Session cleanup failed; it will run again in {Interval}.", Interval);
        }
    }
}
