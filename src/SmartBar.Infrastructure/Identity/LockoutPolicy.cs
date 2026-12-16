namespace SmartBar.Infrastructure.Identity;

public static class LockoutPolicy
{
    public const int MaxFailedAttempts = 20;
    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(5);
}
