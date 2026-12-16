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

    Task ResetPasswordAsync(Guid userId, string newPassword, CancellationToken cancellationToken);

    Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken);
}
