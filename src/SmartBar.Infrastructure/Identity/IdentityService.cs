using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Exceptions;

namespace SmartBar.Infrastructure.Identity;

public class IdentityService(UserManager<ApplicationUser> userManager) : IIdentityService
{
    private static string? _dummyHash;

    public async Task CreateCredentialsAsync(Guid userId, string userName, string password, CancellationToken cancellationToken)
    {
        var account = new ApplicationUser { Id = userId.ToString(), UserName = userName };
        ThrowIfFailed(await userManager.CreateAsync(account, password), "Password");
    }

    public async Task<PasswordCheck> CheckPasswordAsync(Guid userId, string password, CancellationToken cancellationToken)
    {
        var account = await userManager.FindByIdAsync(userId.ToString());
        if (account is null)
        {
            await SimulatePasswordCheckAsync(password, cancellationToken);
            return PasswordCheck.Failed;
        }

        if (await userManager.IsLockedOutAsync(account))
        {
            await SimulatePasswordCheckAsync(password, cancellationToken);
            return PasswordCheck.LockedOut;
        }

        if (await userManager.CheckPasswordAsync(account, password))
        {
            await userManager.ResetAccessFailedCountAsync(account);
            return PasswordCheck.Success;
        }

        await userManager.AccessFailedAsync(account);
        return await userManager.IsLockedOutAsync(account) ? PasswordCheck.LockedOut : PasswordCheck.Failed;
    }

    public Task SimulatePasswordCheckAsync(string password, CancellationToken cancellationToken)
    {
        var dummy = new ApplicationUser();
        var dummyHash = _dummyHash ??= userManager.PasswordHasher.HashPassword(dummy, Guid.NewGuid().ToString());
        userManager.PasswordHasher.VerifyHashedPassword(dummy, dummyHash, password);
        return Task.CompletedTask;
    }

    public async Task SetPasswordAsync(Guid userId, string newPassword, CancellationToken cancellationToken)
        => await ReplacePasswordAsync(await FindAsync(userId), newPassword, unlock: false);

    public async Task ResetPasswordAsync(Guid userId, string newPassword, CancellationToken cancellationToken)
        => await ReplacePasswordAsync(await FindAsync(userId), newPassword, unlock: true);

    /// <summary>One update of the account row: the password is never removed before the new one is saved.</summary>
    private async Task ReplacePasswordAsync(ApplicationUser account, string newPassword, bool unlock)
    {
        foreach (var validator in userManager.PasswordValidators)
            ThrowIfFailed(await validator.ValidateAsync(userManager, account, newPassword), "NewPassword");

        account.PasswordHash = userManager.PasswordHasher.HashPassword(account, newPassword);
        if (unlock)
        {
            account.LockoutEnd = null;
            account.AccessFailedCount = 0;
        }

        ThrowIfFailed(await userManager.UpdateSecurityStampAsync(account), "NewPassword");
    }

    private async Task<ApplicationUser> FindAsync(Guid userId)
        => await userManager.FindByIdAsync(userId.ToString())
           ?? throw new SmartBar.Domain.Exceptions.NotFoundException("Credentials", userId);

    private static void ThrowIfFailed(IdentityResult result, string property)
    {
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
            throw new ConflictException("The account was changed by someone else at the same time. Try again.");
        if (!result.Succeeded)
            throw new ValidationException(result.Errors.Select(e => new ValidationFailure(property, e.Description)));
    }
}
