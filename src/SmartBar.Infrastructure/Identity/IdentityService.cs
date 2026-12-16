using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Infrastructure.Identity;

public class IdentityService(UserManager<ApplicationUser> userManager) : IIdentityService
{
    public async Task CreateCredentialsAsync(Guid userId, string userName, string password, CancellationToken cancellationToken)
    {
        var account = new ApplicationUser { Id = userId.ToString(), UserName = userName };
        ThrowIfFailed(await userManager.CreateAsync(account, password), "Password");
    }

    public async Task<PasswordCheck> CheckPasswordAsync(Guid userId, string password, CancellationToken cancellationToken)
    {
        var account = await userManager.FindByIdAsync(userId.ToString());
        if (account is null)
            return PasswordCheck.Failed;

        if (await userManager.IsLockedOutAsync(account))
            return PasswordCheck.LockedOut;

        if (await userManager.CheckPasswordAsync(account, password))
        {
            await userManager.ResetAccessFailedCountAsync(account);
            return PasswordCheck.Success;
        }

        await userManager.AccessFailedAsync(account);
        return await userManager.IsLockedOutAsync(account) ? PasswordCheck.LockedOut : PasswordCheck.Failed;
    }

    public async Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var account = await FindAsync(userId);
        ThrowIfFailed(await userManager.ChangePasswordAsync(account, currentPassword, newPassword), "CurrentPassword");
    }

    private async Task<ApplicationUser> FindAsync(Guid userId)
        => await userManager.FindByIdAsync(userId.ToString())
           ?? throw new SmartBar.Domain.Exceptions.NotFoundException("Credentials", userId);

    private static void ThrowIfFailed(IdentityResult result, string property)
    {
        if (!result.Succeeded)
            throw new ValidationException(result.Errors.Select(e => new ValidationFailure(property, e.Description)));
    }
}
