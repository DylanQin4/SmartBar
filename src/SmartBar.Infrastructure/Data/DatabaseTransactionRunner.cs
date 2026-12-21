using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Infrastructure.Data;

public class DatabaseTransactionRunner(ApplicationDbContext context) : ITransactionRunner
{
    public async Task RunAsync(Func<Task> action, CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is not null)
        {
            await action();
            return;
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await action();
        await transaction.CommitAsync(cancellationToken);
    }
}
