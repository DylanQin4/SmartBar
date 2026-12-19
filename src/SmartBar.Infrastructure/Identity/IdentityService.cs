using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Identity;
using SmartBar.Application.Common.Interfaces;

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

    public async Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var check = await CheckPasswordAsync(userId, currentPassword, cancellationToken);
        if (check != PasswordCheck.Success)
            throw new ValidationException([new ValidationFailure("CurrentPassword", check == PasswordCheck.LockedOut
                ? "Too many failed attempts: the account is temporarily locked."
                : "Incorrect password.")]);

        await ReplacePasswordAsync(await FindAsync(userId), newPassword);
    }

    public async Task ResetPasswordAsync(Guid userId, string newPassword, CancellationToken cancellationToken)
    {
        var account = await FindAsync(userId);
        await ReplacePasswordAsync(account, newPassword);
        await userManager.SetLockoutEndDateAsync(account, null);
        await userManager.ResetAccessFailedCountAsync(account);
    }

    private async Task ReplacePasswordAsync(ApplicationUser account, string newPassword)
    {
        foreach (var validator in userManager.PasswordValidators)
            ThrowIfFailed(await validator.ValidateAsync(userManager, account, newPassword), "NewPassword");

        if (await userManager.HasPasswordAsync(account))
            ThrowIfFailed(await userManager.RemovePasswordAsync(account), "NewPassword");
        ThrowIfFailed(await userManager.AddPasswordAsync(account, newPassword), "NewPassword");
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
