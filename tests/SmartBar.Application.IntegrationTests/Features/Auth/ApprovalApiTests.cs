using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SmartBar.Infrastructure.Identity;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Auth;

[Collection(PostgresCollection.Name)]
public class ApprovalApiTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private sealed record Setup(ApiFactory Api, HttpClient Admin, HttpClient Cashier, Guid AdminId, Guid SessionId) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Api.DisposeAsync();
    }

    private async Task<Setup> OpenTillAsync()
    {
        var api = new ApiFactory(Database);
        var admin = await api.CreateUserAsync("owner", UserRoles.Administrator);
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        await api.CreateUserAsync("stock", UserRoles.StockManager);
        var adminClient = await api.LoggedInAsync("owner");
        var cashier = await api.LoggedInAsync("rabe");

        var open = await cashier.PostAsJsonAsync("/api/cash-sessions", new { openingFloat = 10_000 });
        open.EnsureSuccessStatusCode();
        return new Setup(api, adminClient, cashier, admin.Id, await open.Content.ReadFromJsonAsync<Guid>());
    }

    private static Task<HttpResponseMessage> CloseTill(HttpClient client, Guid sessionId, object? approval)
        => client.PostAsJsonAsync($"/api/cash-sessions/{sessionId}/close", new { id = sessionId, countedCash = 10_000, approval });

    [Fact]
    public async Task CashierClosingTheTill_NeedsAnAdministratorsPassword()
    {
        await using var setup = await OpenTillAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await CloseTill(setup.Cashier, setup.SessionId, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CloseTill(setup.Cashier, setup.SessionId, new { userName = "owner", password = "Mauvais1!" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CloseTill(setup.Cashier, setup.SessionId, new { userName = "stock", password = ApiFactory.Password })).StatusCode);

        var approved = await CloseTill(setup.Cashier, setup.SessionId, new { userName = "Owner", password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.NoContent, approved.StatusCode);
        using var db = Database.CreateContext();
        Assert.Equal(setup.AdminId.ToString(), (await db.CashSessions.SingleAsync()).ClosedApprovedBy);
    }

    [Fact]
    public async Task AdministratorClosingTheTill_ApprovesThemself()
    {
        await using var setup = await OpenTillAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await CloseTill(setup.Admin, setup.SessionId, null)).StatusCode);

        using var db = Database.CreateContext();
        Assert.Equal(setup.AdminId.ToString(), (await db.CashSessions.SingleAsync()).ClosedApprovedBy);
    }

    [Fact]
    public async Task WrongApprovalPasswords_LockTheAdministratorAccount()
    {
        await using var setup = await OpenTillAsync();

        for (var i = 0; i < LockoutPolicy.MaxFailedAttempts; i++)
            await CloseTill(setup.Cashier, setup.SessionId, new { userName = "owner", password = "Mauvais1!" });

        Assert.Equal(HttpStatusCode.Unauthorized, (await setup.Api.NewDevice().LoginAsync("owner", ApiFactory.Password)).StatusCode);
    }

    [Fact]
    public async Task CashierRemovingALine_NeedsAnAdministratorsPassword()
    {
        await using var setup = await OpenTillAsync();
        var category = await (await setup.Admin.PostAsJsonAsync("/api/categories", new { name = "Bières" })).Content.ReadFromJsonAsync<Guid>();
        var product = await (await setup.Admin.PostAsJsonAsync("/api/products", new
        {
            name = "THB", categoryId = category, type = ProductType.Beverage, sellingPrice = 3000,
            baseUnit = UnitOfMeasure.Bottle, lowStockThreshold = 5
        })).Content.ReadFromJsonAsync<Guid>();
        var order = await (await setup.Cashier.PostAsJsonAsync("/api/orders", new { label = "Table 2" })).Content.ReadFromJsonAsync<Guid>();
        var line = await (await setup.Cashier.PostAsJsonAsync($"/api/orders/{order}/lines",
            new { orderId = order, productId = product, quantity = 1 })).Content.ReadFromJsonAsync<Guid>();

        var refused = await setup.Cashier.DeleteAsync($"/api/orders/{order}/lines/{line}");
        var approved = await setup.Cashier.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/api/orders/{order}/lines/{line}")
        {
            Content = JsonContent.Create(new { userName = "owner", password = ApiFactory.Password })
        });

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, approved.StatusCode);
    }
}
