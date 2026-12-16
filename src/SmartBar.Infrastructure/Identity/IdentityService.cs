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

    private static void ThrowIfFailed(IdentityResult result, string property)
    {
        if (!result.Succeeded)
            throw new ValidationException(result.Errors.Select(e => new ValidationFailure(property, e.Description)));
    }
}
