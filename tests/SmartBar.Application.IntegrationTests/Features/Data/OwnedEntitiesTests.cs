using CleanArchitecture.Infrastructure.Data.Interceptors;
using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Features.Catalog.Products.Commands.SetProductUnits;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Application.IntegrationTests.Features.Data;

[Collection(PostgresCollection.Name)]
public class OwnedEntitiesTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTimeOffset Created = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);

    private ApplicationDbContext AuditedContext(DateTimeOffset now)
        => Database.CreateContext(new AuditableEntityInterceptor(User, new FixedTimeProvider(now)));

    private async Task<Guid> SeedProduct(params ProductUnit[] units)
    {
        var categoryId = await SeedCategory();
        using var ctx = AuditedContext(Created);
        var product = Product.Create("PRD-0001", "Boston", categoryId, ProductType.Cigarette,
            UnitOfMeasure.Piece, new Money(200), null, 0);
        product.SetUnits(units);
        ctx.Products.Add(product);
        await ctx.SaveChangesAsync();
        return product.Id;
    }

    private async Task SetUnits(Guid productId, params ProductUnitInput[] units)
    {
        using var ctx = AuditedContext(Later);
        await new SetProductUnitsCommandHandler(ctx).Handle(
            new SetProductUnitsCommand { ProductId = productId, Units = units }, CancellationToken.None);
    }

    private async Task<Product> Reload(Guid productId)
    {
        using var verify = Database.CreateContext();
        return await verify.Products.SingleAsync(p => p.Id == productId);
    }

    [Fact]
    public async Task AddingAUnit_MarksTheProductModified()
    {
        var productId = await SeedProduct();

        await SetUnits(productId, new ProductUnitInput(UnitOfMeasure.Pack, 20, 3800, null));

        var product = await Reload(productId);
        Assert.Equal(Later, product.LastModified);
        Assert.Equal(User.Id, product.LastModifiedBy);
        Assert.Single(product.Units);
    }

    [Fact]
    public async Task ChangingAUnitPrice_MarksTheProductModified()
    {
        var productId = await SeedProduct(ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800, null));

        await SetUnits(productId, new ProductUnitInput(UnitOfMeasure.Pack, 20, 4000, null));

        Assert.Equal(Later, (await Reload(productId)).LastModified);
    }

    [Fact]
    public async Task RemovingTheLastUnit_MarksTheProductModified()
    {
        var productId = await SeedProduct(ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800, null));

        await SetUnits(productId);

        var product = await Reload(productId);
        Assert.Equal(Later, product.LastModified);
        Assert.Empty(product.Units);
    }

    [Fact]
    public async Task SavingWithoutChanges_DoesNotTouchTheProduct()
    {
        var productId = await SeedProduct(ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800, null));

        using (var ctx = AuditedContext(Later))
        {
            await ctx.Products.SingleAsync(p => p.Id == productId);
            Assert.Equal(0, await ctx.SaveChangesAsync());
        }

        Assert.Equal(Created, (await Reload(productId)).LastModified);
    }
}
