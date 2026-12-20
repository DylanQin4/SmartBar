using Microsoft.EntityFrameworkCore.Diagnostics;

namespace SmartBar.Application.IntegrationTests.Infrastructure;

/// <summary>
/// Runs an action once, just before the context writes: simulates another request committing
/// between a handler's check and its save (check-then-write race).
/// </summary>
public sealed class BeforeSaveInterceptor(Func<Task> action) : SaveChangesInterceptor
{
    private bool _done;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!_done)
        {
            _done = true;
            await action();
        }

        return result;
    }
}
