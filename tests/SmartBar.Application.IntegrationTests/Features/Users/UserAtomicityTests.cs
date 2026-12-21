using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Auth.Commands.ChangeOwnPassword;
using SmartBar.Application.Features.Users.Commands.CreateUser;
using SmartBar.Application.Features.Users.Commands.DeactivateUser;
using SmartBar.Application.Features.Users.Commands.ResetUserPassword;
using SmartBar.Application.Features.Users.Commands.UpdateUser;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Users.Enums;
using SmartBar.Infrastructure.Data;
using SmartBar.Infrastructure.Identity;
using UserAccount = SmartBar.Domain.Features.Users.Entities.User;

namespace SmartBar.Application.IntegrationTests.Features.Users;

/// <summary>
/// Writes that span the profile, the credentials and the sessions: a failure at any step leaves all of them unchanged.
/// </summary>
[Collection(PostgresCollection.Name)]
public class UserAtomicityTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private const string OldPassword = "Ancien2passe!";
    private const string NewPassword = "Nouveau2passe!";
    private const string EndingSessions = "UPDATE \"UserSessions\"";

    private async Task<UserAccount> CreateUser(string userName, UserRoles roles = UserRoles.Cashier)
    {
        using var scope = IdentityScope();
        var user = UserAccount.Create(userName, "Rabe", null, roles);
        ((IApplicationDbContext)scope.Context).Users.Add(user);
        await scope.Identity.CreateCredentialsAsync(user.Id, user.UserName, OldPassword, CancellationToken.None);
        return user;
    }

    private async Task<Guid> StartSession(Guid userId)
    {
        using var ctx = Database.CreateContext();
        return (await new SessionService(ctx, TimeProvider.System).StartAsync(userId, false, CancellationToken.None)).Id;
    }

    private async Task<int> ActiveSessions(Guid userId)
    {
        using var ctx = Database.CreateContext();
        return await ctx.UserSessions.CountAsync(s => s.UserId == userId && s.EndedAt == null);
    }

    private async Task<PasswordCheck> Check(Guid userId, string password)
    {
        using var scope = IdentityScope();
        return await scope.Identity.CheckPasswordAsync(userId, password, CancellationToken.None);
    }

    private static Task Reset(IdentityTestScope scope, Guid userId, string password)
        => new ResetUserPasswordCommandHandler(scope.Context, scope.Identity, new SessionService(scope.Context, TimeProvider.System),
                new DatabaseTransactionRunner(scope.Context))
            .Handle(new ResetUserPasswordCommand(userId, password), CancellationToken.None);

    [Fact]
    public async Task ResetPassword_EndingSessionsFails_KeepsTheOldPasswordAndTheSessions()
    {
        var user = await CreateUser("rabe");
        await StartSession(user.Id);

        using (var scope = IdentityScope(new FailingCommandInterceptor(EndingSessions)))
            await Assert.ThrowsAsync<InvalidOperationException>(() => Reset(scope, user.Id, NewPassword));

        Assert.Equal(PasswordCheck.Success, await Check(user.Id, OldPassword));
        Assert.Equal(1, await ActiveSessions(user.Id));
    }

    [Fact]
    public async Task ResetPassword_LockedAccount_WeakPassword_ChangesNothing()
    {
        var user = await CreateUser("rabe");
        await StartSession(user.Id);
        for (var i = 0; i < LockoutPolicy.MaxFailedAttempts; i++)
            await Check(user.Id, "Mauvais1!");

        using (var scope = IdentityScope())
            await Assert.ThrowsAsync<ValidationException>(() => Reset(scope, user.Id, "court"));

        Assert.Equal(PasswordCheck.LockedOut, await Check(user.Id, OldPassword));
        Assert.Equal(1, await ActiveSessions(user.Id));
    }

    [Fact]
    public async Task ResetPassword_ReplacesThePasswordInOneUpdate_UnlocksAndEndsSessions()
    {
        var user = await CreateUser("rabe");
        await StartSession(user.Id);
        for (var i = 0; i < LockoutPolicy.MaxFailedAttempts; i++)
            await Check(user.Id, "Mauvais1!");

        using (var scope = IdentityScope())
            await Reset(scope, user.Id, NewPassword);

        Assert.Equal(0, await ActiveSessions(user.Id));
        Assert.Equal(PasswordCheck.Failed, await Check(user.Id, OldPassword));
        Assert.Equal(PasswordCheck.Success, await Check(user.Id, NewPassword));
    }

    [Fact]
    public async Task TwoResetsTogether_SecondIsConflictAndTheFirstPasswordWins()
    {
        var user = await CreateUser("rabe");
        var resetMeanwhile = new BeforeSaveInterceptor(async () =>
        {
            using var other = IdentityScope();
            await Reset(other, user.Id, "Premier2passe!");
        });

        using (var scope = IdentityScope(resetMeanwhile))
            await Assert.ThrowsAsync<ConflictException>(() => Reset(scope, user.Id, NewPassword));

        Assert.Equal(PasswordCheck.Success, await Check(user.Id, "Premier2passe!"));
    }

    [Fact]
    public async Task ChangeOwnPassword_EndingSessionsFails_KeepsTheOldPasswordAndTheOtherSessions()
    {
        var user = await CreateUser("rabe");
        var current = await StartSession(user.Id);
        await StartSession(user.Id);
        var me = Substitute.For<IUser>();
        me.Id.Returns(user.Id.ToString());
        me.SessionId.Returns(current);

        using (var scope = IdentityScope(new FailingCommandInterceptor(EndingSessions)))
            await Assert.ThrowsAsync<InvalidOperationException>(() => new ChangeOwnPasswordCommandHandler(me, scope.Identity,
                    new SessionService(scope.Context, TimeProvider.System), new DatabaseTransactionRunner(scope.Context))
                .Handle(new ChangeOwnPasswordCommand(OldPassword, NewPassword), CancellationToken.None));

        Assert.Equal(PasswordCheck.Success, await Check(user.Id, OldPassword));
        Assert.Equal(2, await ActiveSessions(user.Id));
    }

    [Fact]
    public async Task CreateUser_SameUserNameSavedMeanwhile_IsConflictAndLeavesNoOrphanCredentials()
    {
        var createMeanwhile = new BeforeSaveInterceptor(() => CreateUser("rabe"));

        using (var scope = IdentityScope(createMeanwhile))
            await Assert.ThrowsAsync<ConflictException>(() => new CreateUserCommandHandler(scope.Context, scope.Identity)
                .Handle(new CreateUserCommand("rabe", "Rabe", null, [UserRoles.Cashier], NewPassword), CancellationToken.None));

        using var verify = Database.CreateContext();
        Assert.Equal(1, await ((IApplicationDbContext)verify).Users.CountAsync());
        Assert.Equal(1, await verify.Users.CountAsync());
    }

    [Fact]
    public async Task Deactivate_EndingSessionsFails_TheUserStaysActive()
    {
        var user = await CreateUser("rabe");
        await StartSession(user.Id);
        var admin = Substitute.For<IUser>();
        admin.Id.Returns(Guid.NewGuid().ToString());

        using (var ctx = Database.CreateContext(new FailingCommandInterceptor(EndingSessions)))
            await Assert.ThrowsAsync<InvalidOperationException>(() => new DeactivateUserCommandHandler(ctx,
                    new SessionService(ctx, TimeProvider.System), admin, new DatabaseExclusiveLock(ctx))
                .Handle(new DeactivateUserCommand(user.Id), CancellationToken.None));

        using var verify = Database.CreateContext();
        Assert.True((await ((IApplicationDbContext)verify).Users.SingleAsync(u => u.Id == user.Id)).IsActive);
        Assert.Equal(1, await ActiveSessions(user.Id));
    }

    [Fact]
    public async Task UpdateRoles_EndingSessionsFails_KeepsTheOldRoles()
    {
        await CreateUser("owner", UserRoles.Administrator);
        var user = await CreateUser("rabe", UserRoles.Administrator | UserRoles.Cashier);
        await StartSession(user.Id);

        using (var ctx = Database.CreateContext(new FailingCommandInterceptor(EndingSessions)))
            await Assert.ThrowsAsync<InvalidOperationException>(() => new UpdateUserCommandHandler(ctx,
                    new SessionService(ctx, TimeProvider.System), new DatabaseExclusiveLock(ctx))
                .Handle(new UpdateUserCommand(user.Id, "Rabe", null, [UserRoles.Cashier]), CancellationToken.None));

        using var verify = Database.CreateContext();
        Assert.Equal(UserRoles.Administrator | UserRoles.Cashier,
            (await ((IApplicationDbContext)verify).Users.SingleAsync(u => u.Id == user.Id)).Roles);
        Assert.Equal(1, await ActiveSessions(user.Id));
    }
}
