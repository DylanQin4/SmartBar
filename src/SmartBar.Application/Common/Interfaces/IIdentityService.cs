namespace SmartBar.Application.Common.Interfaces;

public interface IIdentityService
{
    Task CreateCredentialsAsync(Guid userId, string userName, string password, CancellationToken cancellationToken);
}
