namespace SmartBar.Application.Common.Interfaces;

public enum PasswordCheck
{
    Success,
    Failed,
    LockedOut
}

public interface IIdentityService
{
    Task CreateCredentialsAsync(Guid userId, string userName, string password, CancellationToken cancellationToken);

    Task<PasswordCheck> CheckPasswordAsync(Guid userId, string password, CancellationToken cancellationToken);

    Task SimulatePasswordCheckAsync(string password, CancellationToken cancellationToken);

    /// <summary>Replaces the password in one update of the account.</summary>
    Task SetPasswordAsync(Guid userId, string newPassword, CancellationToken cancellationToken);

    /// <summary>Replaces the password and unlocks the account, in one update.</summary>
    Task ResetPasswordAsync(Guid userId, string newPassword, CancellationToken cancellationToken);
}
