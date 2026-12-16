using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Users.Entities;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.Common.Security;

public record ApprovalCredentials(string UserName, string Password);

public interface IApprovalService
{
    Task<Guid> ApproveAsync(ApprovalCredentials? credentials, CancellationToken cancellationToken);
}

public class ApprovalService(IUser currentUser, IApplicationDbContext context, IIdentityService identity) : IApprovalService
{
    public async Task<Guid> ApproveAsync(ApprovalCredentials? credentials, CancellationToken cancellationToken)
    {
        if (currentUser.Roles?.Contains(nameof(UserRoles.Administrator)) == true && Guid.TryParse(currentUser.Id, out var currentId))
            return currentId;

        if (credentials is null || string.IsNullOrWhiteSpace(credentials.UserName) || string.IsNullOrEmpty(credentials.Password))
            throw new ForbiddenAccessException("This action requires an administrator's approval.");

        var userName = User.NormalizeUserName(credentials.UserName);
        var approver = await context.Users.AsNoTracking().SingleOrDefaultAsync(u => u.UserName == userName, cancellationToken);

        if (approver is null || !approver.CanApproveSensitiveActions)
        {
            await identity.SimulatePasswordCheckAsync(credentials.Password, cancellationToken);
            throw new ForbiddenAccessException("Approval refused.");
        }

        if (await identity.CheckPasswordAsync(approver.Id, credentials.Password, cancellationToken) != PasswordCheck.Success)
            throw new ForbiddenAccessException("Approval refused.");

        return approver.Id;
    }
}
