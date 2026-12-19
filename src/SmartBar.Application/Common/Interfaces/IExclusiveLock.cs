namespace SmartBar.Application.Common.Interfaces;

public enum ExclusiveLockKey : long
{
    CashierLogin = 0x5B_CA5E,
    Administrators = 0x5B_AD31
}

public interface IExclusiveLock
{
    Task RunAsync(ExclusiveLockKey key, Func<Task> action, CancellationToken cancellationToken);
}
