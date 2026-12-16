using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Users.Enums;
using SmartBar.Infrastructure.Identity;

namespace SmartBar.Application.IntegrationTests.Features.Auth;

[Collection(PostgresCollection.Name)]
public class AuthenticationApiTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private ApiFactory Api(int authenticationPermitLimit = 1000) => new(Database, authenticationPermitLimit);

    [Fact]
    public async Task WithoutSession_IsUnauthorized()
    {
        await using var api = Api();

        var response = await api.NewDevice().GetAsync("/api/orders");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_SetsAnOpaqueHttpOnlyStrictCookie_StoredOnlyAsAHash()
    {
        await using var api = Api();
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var client = api.NewDevice();

        var response = await client.LoginAsync("Rabe", ApiFactory.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var setCookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);

        var token = setCookie.Split(';')[0][(SessionToken.CookieName.Length + 1)..];
        Assert.Equal(43, token.Length);
        Assert.DoesNotContain('.', token);

        using var db = Database.CreateContext();
        var session = await db.UserSessions.SingleAsync();
        Assert.Equal(SessionToken.Hash(token), session.TokenHash);
        Assert.NotEqual(token, session.TokenHash);

        var me = await client.GetFromJsonAsync<MeDto>("/api/auth/me");
        Assert.Equal("rabe", me!.UserName);
        Assert.Equal([UserRoles.Cashier], me.Roles);
    }

    [Fact]
    public async Task WrongPassword_IsUnauthorized_AndTooManyFailuresLockTheAccount()
    {
        await using var api = Api();
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var client = api.NewDevice();

        for (var i = 0; i < LockoutPolicy.MaxFailedAttempts; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync("rabe", "Mauvais1!")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync("rabe", ApiFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task FailuresBelowTheLimit_DoNotLockTheAccount()
    {
        await using var api = Api();
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var client = api.NewDevice();

        for (var i = 0; i < LockoutPolicy.MaxFailedAttempts - 1; i++)
            await client.LoginAsync("rabe", "Mauvais1!");

        Assert.Equal(HttpStatusCode.OK, (await client.LoginAsync("rabe", ApiFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task TooManyLoginAttempts_AreRateLimited()
    {
        await using var api = Api(authenticationPermitLimit: 3);
        var client = api.NewDevice();

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync("nobody", "Mauvais1!")).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.LoginAsync("nobody", "Mauvais1!")).StatusCode);
    }

    [Fact]
    public async Task OnlyOneCashier_CanBeLoggedIn_ButOnSeveralDevices()
    {
        await using var api = Api();
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        await api.CreateUserAsync("koto", UserRoles.Cashier);
        await api.CreateUserAsync("owner", UserRoles.Administrator | UserRoles.Cashier);

        var rabePc = await api.LoggedInAsync("rabe");
        await api.LoggedInAsync("rabe");
        await api.LoggedInAsync("owner");

        Assert.Equal(HttpStatusCode.Conflict, (await api.NewDevice().LoginAsync("koto", ApiFactory.Password)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await rabePc.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await api.NewDevice().LoginAsync("koto", ApiFactory.Password)).StatusCode);

        using (var db = Database.CreateContext())
            await db.UserSessions.ExecuteUpdateAsync(s => s.SetProperty(x => x.EndedAt, DateTime.UtcNow));

        Assert.Equal(HttpStatusCode.OK, (await api.NewDevice().LoginAsync("koto", ApiFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task ConcurrentCashierLogins_OnlyOneSucceeds()
    {
        await using var api = Api();
        var names = new[] { "c1", "c2", "c3", "c4" };
        foreach (var name in names)
            await api.CreateUserAsync($"{name}x", UserRoles.Cashier);

        var responses = await Task.WhenAll(names.Select(n => api.NewDevice().LoginAsync($"{n}x", ApiFactory.Password)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Logout_InvalidatesTheToken()
    {
        await using var api = Api();
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var client = await api.LoggedInAsync("rabe");

        await client.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Roles_RestrictSettingsAndCatalogWrites()
    {
        await using var api = Api();
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        await api.CreateUserAsync("stock", UserRoles.StockManager);
        var cashier = await api.LoggedInAsync("rabe");
        var stockManager = await api.LoggedInAsync("stock");

        Assert.Equal(HttpStatusCode.OK, (await cashier.GetAsync("/api/products")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PostAsJsonAsync("/api/categories", new { name = "Bières" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PutAsJsonAsync("/api/settings", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await stockManager.PostAsJsonAsync("/api/categories", new { name = "Bières" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stockManager.PutAsJsonAsync("/api/settings", new { })).StatusCode);
    }

    [Fact]
    public async Task DeactivatedUser_LosesAccessImmediately()
    {
        await using var api = Api();
        var user = await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var client = await api.LoggedInAsync("rabe");

        using (var db = Database.CreateContext())
        {
            var saved = await ((SmartBar.Application.Common.Interfaces.IApplicationDbContext)db).Users.SingleAsync(u => u.Id == user.Id);
            saved.Deactivate();
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewDevice().LoginAsync("rabe", ApiFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_EndsTheOtherSessions()
    {
        await using var api = Api();
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var pc = await api.LoggedInAsync("rabe");
        var phone = await api.LoggedInAsync("rabe");

        var response = await pc.PostAsJsonAsync("/api/auth/password",
            new { currentPassword = ApiFactory.Password, newPassword = "Nouveau2pass!" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await pc.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.NewDevice().LoginAsync("rabe", "Nouveau2pass!")).StatusCode);
    }

    [Fact]
    public async Task WrongCurrentPasswords_OnPasswordChange_LockTheAccount()
    {
        await using var api = Api();
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var client = await api.LoggedInAsync("rabe");

        for (var i = 0; i < LockoutPolicy.MaxFailedAttempts; i++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/password",
                new { currentPassword = "Mauvais1!", newPassword = "Nouveau2pass!" });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        var withRightPassword = await client.PostAsJsonAsync("/api/auth/password",
            new { currentPassword = ApiFactory.Password, newPassword = "Nouveau2pass!" });

        Assert.Equal(HttpStatusCode.BadRequest, withRightPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewDevice().LoginAsync("rabe", ApiFactory.Password)).StatusCode);
    }

    private record MeDto(Guid Id, string UserName, List<UserRoles> Roles);
}
