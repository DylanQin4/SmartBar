using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Infrastructure.Data;

public class DatabaseExclusiveLock(ApplicationDbContext context) : IExclusiveLock
{
    public async Task RunAsync(ExclusiveLockKey key, Func<Task> action, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({(long)key})", cancellationToken);
        await action();
        await transaction.CommitAsync(cancellationToken);
    }
}
