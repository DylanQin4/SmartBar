using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace SmartBar.Application.IntegrationTests.Infrastructure;

/// <summary>Fails every SQL command whose text contains <paramref name="marker"/>, to simulate a database error mid-way.</summary>
public sealed class FailingCommandInterceptor(string marker) : DbCommandInterceptor
{
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
        => command.CommandText.Contains(marker) ? throw new InvalidOperationException("Simulated database failure.") : ValueTask.FromResult(result);

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        => command.CommandText.Contains(marker) ? throw new InvalidOperationException("Simulated database failure.") : ValueTask.FromResult(result);
}
