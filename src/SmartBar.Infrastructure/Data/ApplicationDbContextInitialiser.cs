using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Users.Entities;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Infrastructure.Data;

public static class InitialiserExtensions
{
    public static async Task InitialiseDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var initialiser = scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitialiser>();

        if (app.Environment.IsDevelopment())
            await initialiser.InitialiseAsync();

        await initialiser.SeedAsync();
    }
}

public class ApplicationDbContextInitialiser(
    ILogger<ApplicationDbContextInitialiser> logger,
    ApplicationDbContext context,
    IIdentityService identityService,
    IConfiguration configuration,
    IHostEnvironment environment)
{
    public const string AdminUserNameKey = "Bootstrap:Admin:UserName";
    public const string AdminPasswordKey = "Bootstrap:Admin:Password";

    public async Task InitialiseAsync()
    {
        try
        {
            await context.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while initialising the database.");
            throw;
        }
    }

    public const int SeedAttempts = 6;

    public TimeSpan SeedRetryDelay { get; set; } = TimeSpan.FromSeconds(5);

    public async Task SeedAsync()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await SeedFirstAdministratorAsync();
                return;
            }
            catch (Exception ex) when (!environment.IsDevelopment())
            {
                context.ChangeTracker.Clear();
                if (attempt == SeedAttempts)
                {
                    logger.LogError(ex, "Could not check or create the first administrator after {Attempts} attempts. The API starts anyway: apply the migrations, then restart it.", SeedAttempts);
                    return;
                }

                logger.LogWarning(ex, "Database not ready (attempt {Attempt} of {Attempts}); retrying in {Delay}.", attempt, SeedAttempts, SeedRetryDelay);
                await Task.Delay(SeedRetryDelay);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An error occurred while seeding the database.");
                throw;
            }
        }
    }

    private async Task SeedFirstAdministratorAsync()
    {
        var users = ((IApplicationDbContext)context).Users;
        if (await users.AnyAsync())
            return;

        var userName = configuration[AdminUserNameKey] ?? (environment.IsDevelopment() ? "admin" : null);
        var password = configuration[AdminPasswordKey] ?? (environment.IsDevelopment() ? "Administrator1!" : null);
        if (userName is null || password is null)
        {
            logger.LogWarning("No user exists and {Key} is not configured: no administrator was created.", AdminUserNameKey);
            return;
        }

        var administrator = User.Create(userName, "Administrator", null, UserRoles.Administrator);
        users.Add(administrator);
        await identityService.CreateCredentialsAsync(administrator.Id, administrator.UserName, password, CancellationToken.None);
        logger.LogInformation("First administrator {UserName} created.", administrator.UserName);
    }
}
