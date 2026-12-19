using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Application.IntegrationTests.Features.Users;

[Collection(PostgresCollection.Name)]
public class FirstAdministratorSeedTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly PostgresFixture _fixture = fixture;

    private ApplicationDbContextInitialiser Initialiser(ApplicationDbContext context, string environmentName)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        return new ApplicationDbContextInitialiser(
            NullLogger<ApplicationDbContextInitialiser>.Instance,
            context,
            Substitute.For<IIdentityService>(),
            new ConfigurationBuilder().Build(),
            environment)
        {
            SeedRetryDelay = TimeSpan.Zero
        };
    }

    private ApplicationDbContext UnreachableDatabase()
        => PostgresFixture.CreateContext(_fixture.ConnectionStringFor($"missing_{Guid.NewGuid():N}"));

    [Fact]
    public async Task OutsideDevelopment_AnUnreachableDatabase_DoesNotStopTheStartup()
    {
        await using var context = UnreachableDatabase();

        await Initialiser(context, Environments.Production).SeedAsync();
    }

    [Fact]
    public async Task InDevelopment_AnUnreachableDatabase_FailsFast()
    {
        await using var context = UnreachableDatabase();

        await Assert.ThrowsAnyAsync<Exception>(() => Initialiser(context, Environments.Development).SeedAsync());
    }
}
