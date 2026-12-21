namespace SmartBar.Application.Common.Interfaces;

/// <summary>
/// Runs writes that do not go through a single SaveChangesAsync (identity updates, bulk updates such as
/// ending sessions) in one database transaction: all are committed, or none. Joins the current transaction if any.
/// </summary>
public interface ITransactionRunner
{
    Task RunAsync(Func<Task> action, CancellationToken cancellationToken);
}
