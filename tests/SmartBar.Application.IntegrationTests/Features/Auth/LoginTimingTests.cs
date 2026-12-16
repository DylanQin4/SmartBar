using NSubstitute;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Auth.Commands.Login;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Users.Enums;
using UserAccount = SmartBar.Domain.Features.Users.Entities.User;

namespace SmartBar.Application.IntegrationTests.Features.Auth;

[Collection(PostgresCollection.Name)]
public class LoginTimingTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    [Theory]
    [InlineData("nobody")]
    [InlineData("former")]
    public async Task UnknownOrInactiveUser_StillHashesThePassword(string userName)
    {
        using (var ctx = Database.CreateContext())
        {
            var former = UserAccount.Create("former", "Former", null, UserRoles.Cashier);
            former.Deactivate();
            ((IApplicationDbContext)ctx).Users.Add(former);
            await ctx.SaveChangesAsync();
        }

        var identity = Substitute.For<IIdentityService>();
        using var context = Database.CreateContext();
        var handler = new LoginCommandHandler(context, identity, Substitute.For<ISessionService>());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => handler.Handle(new LoginCommand(userName, "Mot2passe!"), CancellationToken.None));

        await identity.Received(1).SimulatePasswordCheckAsync("Mot2passe!", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SimulatedCheck_CostsAsMuchAsARealOne()
    {
        using var scope = IdentityScope();
        var user = UserAccount.Create("rabe", "Rabe", null, UserRoles.Cashier);
        ((IApplicationDbContext)scope.Context).Users.Add(user);
        await scope.Identity.CreateCredentialsAsync(user.Id, user.UserName, "Mot2passe!", CancellationToken.None);
        await scope.Identity.SimulatePasswordCheckAsync("warm-up", CancellationToken.None);

        var simulated = System.Diagnostics.Stopwatch.StartNew();
        await scope.Identity.SimulatePasswordCheckAsync("Mauvais1!", CancellationToken.None);
        simulated.Stop();
        var real = System.Diagnostics.Stopwatch.StartNew();
        await scope.Identity.CheckPasswordAsync(user.Id, "Mauvais1!", CancellationToken.None);
        real.Stop();

        Assert.True(simulated.Elapsed > real.Elapsed / 4, $"simulated {simulated.ElapsedMilliseconds} ms, real {real.ElapsedMilliseconds} ms");
    }
}
