using System.Net;
using System.Net.Http.Json;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Sales.Api;

[Collection(PostgresCollection.Name)]
public class SalesApiTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static async Task<Guid> Created(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private static async Task<Guid> CreateProduct(HttpClient admin)
    {
        var categoryId = await Created(await admin.PostAsJsonAsync("/api/categories", new { name = "Boissons" }));
        return await Created(await admin.PostAsJsonAsync("/api/products", new
        {
            name = "THB", categoryId, type = (int)ProductType.Beverage, baseUnit = (int)UnitOfMeasure.Bottle, sellingPrice = 3000
        }));
    }

    private static Task<HttpResponseMessage> AddLine(HttpClient client, Guid orderId, Guid productId)
        => client.PostAsJsonAsync($"/api/orders/{orderId}/lines", new { orderId, productId, quantity = 1 });

    private static Task<HttpResponseMessage> Pay(HttpClient client, Guid orderId, decimal amount)
        => client.PostAsJsonAsync($"/api/orders/{orderId}/payments", new { amount, method = (int)PaymentMethod.Cash });

    [Fact]
    public async Task Selling_IsForCashiersAndAdministrators()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        await api.CreateUserAsync("stock", UserRoles.StockManager);
        var admin = await api.LoggedInAsync("owner");
        var cashier = await api.LoggedInAsync("rabe");
        var stock = await api.LoggedInAsync("stock");
        var productId = await CreateProduct(admin);
        Assert.Equal(HttpStatusCode.Created, (await cashier.PostAsJsonAsync("/api/cash-sessions", new { openingFloat = 10_000 })).StatusCode);

        var orderId = await Created(await cashier.PostAsJsonAsync("/api/orders", new { label = "Table 2" }));
        var lineId = await (await AddLine(cashier, orderId, productId)).Content.ReadFromJsonAsync<Guid>();

        Assert.Equal(HttpStatusCode.Forbidden, (await stock.PostAsJsonAsync("/api/orders", new { label = "Table 3" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AddLine(stock, orderId, productId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Pay(stock, orderId, 1_000)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stock.DeleteAsync($"/api/orders/{orderId}/lines/{lineId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stock.PutAsync($"/api/orders/{orderId}/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stock.GetAsync("/api/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stock.GetAsync($"/api/orders/{orderId}")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Pay(cashier, orderId, 1_000)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Pay(admin, orderId, 2_000)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/orders/{orderId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cashier.PutAsync($"/api/orders/{orderId}/close", null)).StatusCode);
    }

    [Fact]
    public async Task ErrorCodes()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        var admin = await api.LoggedInAsync("owner");
        var productId = await CreateProduct(admin);
        var orderId = await Created(await admin.PostAsJsonAsync("/api/orders", new { label = "Table 2" }));
        await AddLine(admin, orderId, productId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Pay(admin, orderId, 1_000)).StatusCode);
        await admin.PostAsJsonAsync("/api/cash-sessions", new { openingFloat = 10_000 });
        var overpaid = await Pay(admin, orderId, 3_001);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, overpaid.StatusCode);
        Assert.DoesNotContain("stackTrace", await overpaid.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.PutAsync($"/api/orders/{orderId}/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/orders", new { label = " " })).StatusCode);

        var unknown = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/orders/{unknown}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Pay(admin, unknown, 1_000)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsync($"/api/orders/{unknown}/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync("/api/orders", new { label = "Table 3", customerId = unknown })).StatusCode);
    }
}
