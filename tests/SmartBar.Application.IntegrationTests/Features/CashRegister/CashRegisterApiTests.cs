using System.Net;
using System.Net.Http.Json;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.IntegrationTests.Features.CashRegister;

[Collection(PostgresCollection.Name)]
public class CashRegisterApiTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static Task<HttpResponseMessage> Open(HttpClient client, decimal openingFloat = 10_000)
        => client.PostAsJsonAsync("/api/cash-sessions", new { openingFloat });

    private static Task<HttpResponseMessage> Transfer(HttpClient client, CashDirection direction, decimal amount, string notes)
        => client.PostAsJsonAsync("/api/cash-sessions/current/transfers", new { direction = (int)direction, amount, notes });

    [Fact]
    public async Task TheTill_IsForCashiersAndAdministrators()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        await api.CreateUserAsync("stock", UserRoles.StockManager);
        var admin = await api.LoggedInAsync("owner");
        var cashier = await api.LoggedInAsync("rabe");
        var stock = await api.LoggedInAsync("stock");

        Assert.Equal(HttpStatusCode.Forbidden, (await Open(stock)).StatusCode);
        var open = await Open(cashier);
        Assert.Equal(HttpStatusCode.Created, open.StatusCode);
        var sessionId = await open.Content.ReadFromJsonAsync<Guid>();

        Assert.Equal(HttpStatusCode.Forbidden, (await Transfer(stock, CashDirection.In, 1_000, "Banque")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stock.GetAsync("/api/cash-sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stock.GetAsync("/api/cash-sessions/current")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stock.GetAsync($"/api/cash-sessions/{sessionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stock.PostAsJsonAsync($"/api/cash-sessions/{sessionId}/close",
            new { id = sessionId, countedCash = 10_000 })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewDevice().GetAsync("/api/cash-sessions/current")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Transfer(cashier, CashDirection.In, 1_000, "Banque")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Transfer(admin, CashDirection.Out, 500, "Armoire")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cashier.GetAsync("/api/cash-sessions/current")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/cash-sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/cash-sessions/{sessionId}/close",
            new { id = sessionId, countedCash = 10_500 })).StatusCode);
    }

    [Fact]
    public async Task ErrorCodes()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        var admin = await api.LoggedInAsync("owner");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.GetAsync("/api/cash-sessions/current")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Transfer(admin, CashDirection.In, 1_000, "Banque")).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await Open(admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Open(admin)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Transfer(admin, CashDirection.In, 1_000, " ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Transfer(admin, CashDirection.In, 0, "Banque")).StatusCode);
        var overdraw = await Transfer(admin, CashDirection.Out, 10_001, "Banque");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, overdraw.StatusCode);
        Assert.DoesNotContain("stackTrace", await overdraw.Content.ReadAsStringAsync());

        var unknown = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/cash-sessions/{unknown}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync($"/api/cash-sessions/{unknown}/close",
            new { id = unknown, countedCash = 0 })).StatusCode);
    }
}
