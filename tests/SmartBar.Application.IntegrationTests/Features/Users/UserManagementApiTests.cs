using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SmartBar.Infrastructure.Identity;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Users;

[Collection(PostgresCollection.Name)]
public class UserManagementApiTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private record UserRow(Guid Id, string UserName, List<UserRoles> Roles, bool IsActive);

    private record SessionRow(Guid Id, Guid UserId, string UserName);

    private async Task<(ApiFactory Api, HttpClient Admin, Guid AdminId)> AdminAsync()
    {
        var api = new ApiFactory(Database);
        var admin = await api.CreateUserAsync("owner", UserRoles.Administrator);
        return (api, await api.LoggedInAsync("owner"), admin.Id);
    }

    private static async Task<Guid> Create(HttpClient admin, string userName, params UserRoles[] roles)
    {
        var response = await admin.PostAsJsonAsync("/api/users",
            new { userName, firstName = userName, roles, password = ApiFactory.Password });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    [Fact]
    public async Task Administrator_CreatesAUser_WhoCanLogIn_AndOnlyAdministratorsManageUsers()
    {
        var (api, admin, _) = await AdminAsync();
        await using var _ = api;

        await Create(admin, "Rabe", UserRoles.Cashier);

        var users = await admin.GetFromJsonAsync<List<UserRow>>("/api/users");
        Assert.Contains(users!, u => u.UserName == "rabe" && u.Roles.SequenceEqual([UserRoles.Cashier]) && u.IsActive);

        var cashier = await api.LoggedInAsync("rabe");
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task Create_TakenUserNameOrForbiddenRoles_AreRejected()
    {
        var (api, admin, _) = await AdminAsync();
        await using var _ = api;
        await Create(admin, "rabe", UserRoles.Cashier);

        var duplicate = await admin.PostAsJsonAsync("/api/users",
            new { userName = "RABE", firstName = "Rabe", roles = new[] { UserRoles.Cashier }, password = ApiFactory.Password });
        var cashierAndStock = await admin.PostAsJsonAsync("/api/users",
            new { userName = "koto", firstName = "Koto", roles = new[] { UserRoles.Cashier, UserRoles.StockManager }, password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cashierAndStock.StatusCode);
    }

    [Fact]
    public async Task Deactivate_EndsSessions_AndReactivate_RestoresLogin()
    {
        var (api, admin, _) = await AdminAsync();
        await using var _ = api;
        var id = await Create(admin, "rabe", UserRoles.Cashier);
        var cashier = await api.LoggedInAsync("rabe");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/users/{id}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cashier.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewDevice().LoginAsync("rabe", ApiFactory.Password)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/users/{id}/reactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.NewDevice().LoginAsync("rabe", ApiFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task TheLastActiveAdministrator_CannotBeDeactivatedOrDemoted()
    {
        var (api, admin, adminId) = await AdminAsync();
        await using var _ = api;

        var selfDeactivate = await admin.PostAsync($"/api/users/{adminId}/deactivate", null);
        var demote = await admin.PutAsJsonAsync($"/api/users/{adminId}",
            new { firstName = "Owner", roles = new[] { UserRoles.StockManager } });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, selfDeactivate.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, demote.StatusCode);

        var promote = await admin.PutAsJsonAsync($"/api/users/{adminId}",
            new { firstName = "Owner", roles = new[] { UserRoles.Administrator, UserRoles.Cashier, UserRoles.StockManager } });
        Assert.Equal(HttpStatusCode.NoContent, promote.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_ReplacesThePassword_UnlocksAndEndsSessions()
    {
        var (api, admin, _) = await AdminAsync();
        await using var _ = api;
        var id = await Create(admin, "rabe", UserRoles.Cashier);
        var cashier = await api.LoggedInAsync("rabe");
        for (var i = 0; i < LockoutPolicy.MaxFailedAttempts; i++)
            await api.NewDevice().LoginAsync("rabe", "Mauvais1!");

        var response = await admin.PostAsJsonAsync($"/api/users/{id}/password", new { newPassword = "Nouveau2pass!" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cashier.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewDevice().LoginAsync("rabe", ApiFactory.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.NewDevice().LoginAsync("rabe", "Nouveau2pass!")).StatusCode);
    }

    [Fact]
    public async Task Administrator_EndsACashierSession_SoAnotherCashierCanLogIn()
    {
        var (api, admin, _) = await AdminAsync();
        await using var _ = api;
        await Create(admin, "rabe", UserRoles.Cashier);
        await Create(admin, "koto", UserRoles.Cashier);
        await api.LoggedInAsync("rabe");
        Assert.Equal(HttpStatusCode.Conflict, (await api.NewDevice().LoginAsync("koto", ApiFactory.Password)).StatusCode);

        var sessions = await admin.GetFromJsonAsync<List<SessionRow>>("/api/users/sessions");
        var rabeSession = Assert.Single(sessions!, s => s.UserName == "rabe");
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/users/sessions/{rabeSession.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await api.NewDevice().LoginAsync("koto", ApiFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task TwoAdministrators_DeactivatingEachOtherAtOnce_LeaveOneActive()
    {
        await using var api = new ApiFactory(Database);
        for (var round = 0; round < 5; round++)
        {
            var a = await api.CreateUserAsync($"admina{round}", UserRoles.Administrator);
            var b = await api.CreateUserAsync($"adminb{round}", UserRoles.Administrator);
            var asA = await api.LoggedInAsync($"admina{round}");
            var asB = await api.LoggedInAsync($"adminb{round}");

            var responses = await Task.WhenAll(
                asA.PostAsync($"/api/users/{b.Id}/deactivate", null),
                asB.PutAsJsonAsync($"/api/users/{a.Id}", new { firstName = "A", roles = new[] { UserRoles.Cashier } }));

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
            Assert.Single(responses, r => r.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);

            using var db = Database.CreateContext();
            var activeAdministrators = await ((SmartBar.Application.Common.Interfaces.IApplicationDbContext)db).Users
                .CountAsync(u => u.IsActive && (u.Roles & UserRoles.Administrator) == UserRoles.Administrator);
            Assert.Equal(1, activeAdministrators);

            await ((SmartBar.Application.Common.Interfaces.IApplicationDbContext)db).Users.ExecuteDeleteAsync();
        }
    }
}
