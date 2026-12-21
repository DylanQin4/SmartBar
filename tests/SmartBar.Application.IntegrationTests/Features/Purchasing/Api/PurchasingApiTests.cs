using System.Net;
using System.Net.Http.Json;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Purchasing.Constants;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Purchasing.Api;

[Collection(PostgresCollection.Name)]
public class PurchasingApiTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static async Task<Guid> CreatedId(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private static Task<HttpResponseMessage> CreateOrder(HttpClient client)
        => client.PostAsJsonAsync("/api/purchase-orders", new { supplierId = SupplierDefaults.WalkInId, purchaseDate = DateTime.UtcNow });

    private static Task<HttpResponseMessage> AddLine(HttpClient client, Guid orderId, Guid productId)
        => client.PostAsJsonAsync($"/api/purchase-orders/{orderId}/lines", new
        {
            purchaseOrderId = orderId, productId, quantity = 10, unit = (int)UnitOfMeasure.Piece, unitPrice = 1000
        });

    private static Task<HttpResponseMessage> Pay(HttpClient client, Guid orderId, decimal amount)
        => client.PostAsJsonAsync($"/api/purchase-orders/{orderId}/payments", new
        {
            purchaseOrderId = orderId, amount, paymentMethod = (int)PaymentMethod.Cash, paidAt = DateTime.UtcNow, paidFromTill = false
        });

    private static async Task<Guid> CreateProduct(HttpClient client)
    {
        var categoryId = await CreatedId(await client.PostAsJsonAsync("/api/categories", new { name = "Boissons" }));
        return await CreatedId(await client.PostAsJsonAsync("/api/products", new
        {
            name = "THB", categoryId, type = (int)ProductType.Beverage, baseUnit = (int)UnitOfMeasure.Piece, sellingPrice = 3000
        }));
    }

    [Fact]
    public async Task PurchasingWrites_AreForAdministratorsAndStockManagers()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        await api.CreateUserAsync("stock", UserRoles.StockManager);
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var admin = await api.LoggedInAsync("owner");
        var stock = await api.LoggedInAsync("stock");
        var cashier = await api.LoggedInAsync("rabe");
        var productId = await CreateProduct(admin);

        var orderId = await CreatedId(await CreateOrder(stock));
        Assert.Equal(HttpStatusCode.OK, (await AddLine(stock, orderId, productId)).StatusCode);
        var supplierId = await CreatedId(await admin.PostAsJsonAsync("/api/suppliers", new { name = "Star" }));

        Assert.Equal(HttpStatusCode.Created, (await cashier.PostAsJsonAsync("/api/cash-sessions", new { openingFloat = 50_000 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stock.PostAsJsonAsync($"/api/purchase-orders/{orderId}/payments", new
        {
            purchaseOrderId = orderId, amount = 1000, paymentMethod = (int)PaymentMethod.Cash, paidAt = DateTime.UtcNow, paidFromTill = true
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Pay(stock, orderId, 1000)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/purchase-orders/{orderId}/payments", new
        {
            purchaseOrderId = orderId, amount = 1000, paymentMethod = (int)PaymentMethod.Cash, paidAt = DateTime.UtcNow, paidFromTill = true
        })).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await CreateOrder(cashier)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AddLine(cashier, orderId, productId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Pay(cashier, orderId, 1000)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PutAsync($"/api/purchase-orders/{orderId}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PostAsJsonAsync("/api/suppliers", new { name = "Jirama" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PutAsJsonAsync($"/api/suppliers/{supplierId}", new { id = supplierId, name = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PutAsync($"/api/suppliers/{supplierId}/deactivate", null)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await cashier.GetAsync("/api/purchase-orders")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cashier.GetAsync($"/api/suppliers/{supplierId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewDevice().GetAsync("/api/purchase-orders")).StatusCode);
    }

    [Fact]
    public async Task BusinessRuleViolations_Are422_AndADuplicateSupplierIs400()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        var admin = await api.LoggedInAsync("owner");
        var productId = await CreateProduct(admin);
        var orderId = await CreatedId(await CreateOrder(admin));
        await AddLine(admin, orderId, productId);

        var overpaid = await Pay(admin, orderId, 10_001);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, overpaid.StatusCode);
        Assert.DoesNotContain("stackTrace", await overpaid.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, (await Pay(admin, orderId, 1_000)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.PutAsync($"/api/purchase-orders/{orderId}/cancel", null)).StatusCode);

        var cancelledId = await CreatedId(await CreateOrder(admin));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/purchase-orders/{cancelledId}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AddLine(admin, cancelledId, productId)).StatusCode);

        await CreatedId(await admin.PostAsJsonAsync("/api/suppliers", new { name = "Star" }));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/suppliers", new { name = " Star " })).StatusCode);
    }
}
