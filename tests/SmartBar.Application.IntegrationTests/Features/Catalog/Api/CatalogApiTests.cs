using System.Net;
using System.Net.Http.Json;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Catalog.Api;

[Collection(PostgresCollection.Name)]
public class CatalogApiTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static Task<HttpResponseMessage> CreateCategory(HttpClient client, string name)
        => client.PostAsJsonAsync("/api/categories", new { name });

    private static async Task<Guid> CreatedId(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<Guid>();
    }

    private static async Task<Guid> CreateProduct(HttpClient client, Guid categoryId, string name = "Savon")
        => await CreatedId(await client.PostAsJsonAsync("/api/products", new
        {
            name,
            categoryId,
            type = (int)ProductType.Grocery,
            baseUnit = (int)UnitOfMeasure.Piece,
            sellingPrice = 1000
        }));

    [Fact]
    public async Task CatalogWrites_AreForAdministratorsAndStockManagers()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        await api.CreateUserAsync("stock", UserRoles.StockManager);
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var admin = await api.LoggedInAsync("owner");
        var stock = await api.LoggedInAsync("stock");
        var cashier = await api.LoggedInAsync("rabe");

        var categoryId = await CreatedId(await CreateCategory(admin, "Boissons"));
        await CreatedId(await CreateCategory(stock, "Épicerie"));
        var productId = await CreateProduct(stock, categoryId);

        Assert.Equal(HttpStatusCode.Forbidden, (await CreateCategory(cashier, "Snacks")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PutAsJsonAsync($"/api/categories/{categoryId}", new { id = categoryId, name = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.DeleteAsync($"/api/categories/{categoryId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PostAsJsonAsync("/api/products", new { name = "Y", categoryId })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PutAsJsonAsync($"/api/products/{productId}/units", new { productId, units = Array.Empty<object>() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PutAsync($"/api/products/{productId}/deactivate", null)).StatusCode);
    }

    [Fact]
    public async Task CatalogReads_AreForAnyAuthenticatedUser()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var admin = await api.LoggedInAsync("owner");
        var cashier = await api.LoggedInAsync("rabe");
        var categoryId = await CreatedId(await CreateCategory(admin, "Boissons"));
        var productId = await CreateProduct(admin, categoryId);

        Assert.Equal(HttpStatusCode.OK, (await cashier.GetAsync("/api/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cashier.GetAsync($"/api/categories/{categoryId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cashier.GetAsync("/api/products")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cashier.GetAsync($"/api/products/{productId}")).StatusCode);

        var anonymous = api.NewDevice();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/products")).StatusCode);
    }

    [Fact]
    public async Task DeleteCategoryInUse_Is409WithoutInternalDetails()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        var admin = await api.LoggedInAsync("owner");
        var categoryId = await CreatedId(await CreateCategory(admin, "Boissons"));
        await CreateProduct(admin, categoryId);

        var response = await admin.DeleteAsync($"/api/categories/{categoryId}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("cannot be deleted", body);
        Assert.DoesNotContain("stackTrace", body);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/categories/{categoryId}")).StatusCode);
    }

    [Fact]
    public async Task UnknownIds_Are404()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        var admin = await api.LoggedInAsync("owner");
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/categories/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"/api/categories/{id}", new { id, name = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/categories/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/products/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsync($"/api/products/{id}/deactivate", null)).StatusCode);
    }
}
