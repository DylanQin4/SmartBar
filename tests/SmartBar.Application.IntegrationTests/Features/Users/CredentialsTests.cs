using System.Buffers.Binary;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.IntegrationTests.Infrastructure;
using UserAccount = SmartBar.Domain.Features.Users.Entities.User;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Users;

[Collection(PostgresCollection.Name)]
public class CredentialsTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<UserAccount> CreateUser(string userName, string password)
    {
        using var scope = IdentityScope();
        var ctx = scope.Context;
        var user = UserAccount.Create(userName, "Rabe", null, UserRoles.Cashier);
        ((IApplicationDbContext)ctx).Users.Add(user);
        await scope.Identity.CreateCredentialsAsync(user.Id, user.UserName, password, CancellationToken.None);
        return user;
    }

    [Fact]
    public async Task Create_SavesProfileAndCredentialsTogether_WithASaltedHash()
    {
        var first = await CreateUser("rabe", "Mot2passe!");
        var second = await CreateUser("koto", "Mot2passe!");

        using var verify = Database.CreateContext();
        Assert.Equal(2, await ((IApplicationDbContext)verify).Users.CountAsync());
        var hashes = await verify.Users
            .Where(a => a.Id == first.Id.ToString() || a.Id == second.Id.ToString())
            .Select(a => a.PasswordHash!)
            .ToListAsync();

        Assert.Equal(2, hashes.Count);
        Assert.NotEqual(hashes[0], hashes[1]);
        Assert.DoesNotContain(hashes, h => h.Contains("Mot2passe!"));

        var bytes = Convert.FromBase64String(hashes[0]);
        Assert.Equal(0x01, bytes[0]);
        Assert.Equal(220_000u, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(5)));
        Assert.Equal(16u, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(9)));
    }

    [Fact]
    public async Task Create_WeakPassword_FailsValidation_AndSavesNothing()
    {
        await Assert.ThrowsAsync<ValidationException>(() => CreateUser("rabe", "court"));

        using var verify = Database.CreateContext();
        Assert.Equal(0, await ((IApplicationDbContext)verify).Users.CountAsync());
        Assert.Equal(0, await verify.Users.CountAsync());
    }
}
