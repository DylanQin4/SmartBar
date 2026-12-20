using Microsoft.EntityFrameworkCore;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Sales.Entities;
using SmartBar.Domain.Features.Stock.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Stock;

[Collection(PostgresCollection.Name)]
public class StockServiceTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task TwoMovementsForANewProduct_InOneTransaction_ShareOneStockItem()
    {
        var productId = Guid.NewGuid();

        using (var ctx = Database.CreateContext())
        {
            var stock = StockFor(ctx);
            await stock.RecordAsync(productId, 10, StockDirection.In, StockMovementType.Purchase, null, null, null, null, CancellationToken.None);
            await stock.RecordAsync(productId, 3, StockDirection.Out, StockMovementType.Sale, null, null, null, null, CancellationToken.None);
            await ctx.SaveChangesAsync();
        }

        using var verify = Database.CreateContext();
        var item = await verify.StockItems.SingleAsync(s => s.ProductId == productId);
        Assert.Equal(7, item.QuantityOnHand);
        Assert.Equal(2, await verify.StockMovements.CountAsync(m => m.ProductId == productId));
    }

    [Fact]
    public async Task SaleBeyondStock_GoesNegative()
    {
        var productId = Guid.NewGuid();

        using (var ctx = Database.CreateContext())
        {
            await StockFor(ctx).RecordAsync(productId, 2, StockDirection.Out, StockMovementType.Sale, null, null, null, null, CancellationToken.None);
            await ctx.SaveChangesAsync();
        }

        using var verify = Database.CreateContext();
        Assert.Equal(-2, (await verify.StockItems.SingleAsync(s => s.ProductId == productId)).QuantityOnHand);
    }

    private async Task SaveSaleConcurrently(Guid productId, int sales)
    {
        var contexts = Enumerable.Range(0, sales).Select(_ => Database.CreateContext()).ToList();
        try
        {
            foreach (var ctx in contexts)
                await StockFor(ctx).RecordAsync(productId, 1, StockDirection.Out, StockMovementType.Sale, null, null, null, null, CancellationToken.None);

            await Task.WhenAll(contexts.Select(ctx => ctx.SaveChangesAsync()));
        }
        finally
        {
            foreach (var ctx in contexts)
                await ctx.DisposeAsync();
        }
    }

    [Fact]
    public async Task ConcurrentSales_OfANewProduct_CreateOneItem_AndLoseNoUpdate()
    {
        var productId = Guid.NewGuid();

        await SaveSaleConcurrently(productId, 5);

        using var verify = Database.CreateContext();
        Assert.Equal(-5, (await verify.StockItems.SingleAsync(s => s.ProductId == productId)).QuantityOnHand);
    }

    [Fact]
    public async Task ConcurrentSales_OfAProductInStock_LoseNoUpdate()
    {
        var productId = Guid.NewGuid();
        using (var ctx = Database.CreateContext())
        {
            await StockFor(ctx).RecordAsync(productId, 10, StockDirection.In, StockMovementType.Purchase, null, null, null, null, CancellationToken.None);
            await ctx.SaveChangesAsync();
        }

        await SaveSaleConcurrently(productId, 5);

        using var verify = Database.CreateContext();
        Assert.Equal(5, (await verify.StockItems.SingleAsync(s => s.ProductId == productId)).QuantityOnHand);
        Assert.Equal(6, await verify.StockMovements.CountAsync(m => m.ProductId == productId));
    }

    [Fact]
    public async Task FailedSave_LeavesStockUntouched()
    {
        var productId = Guid.NewGuid();
        using (var first = Database.CreateContext())
        {
            first.Orders.Add(Order.Create("CMD-00001", "Table 1"));
            await first.SaveChangesAsync();
        }

        using var ctx = Database.CreateContext();
        await StockFor(ctx).RecordAsync(productId, 1, StockDirection.Out, StockMovementType.Sale, null, null, null, null, CancellationToken.None);
        ctx.Orders.Add(Order.Create("CMD-00001", "Table 2")); // duplicate number: the whole save fails

        await Assert.ThrowsAsync<ConflictException>(() => ctx.SaveChangesAsync());

        using var verify = Database.CreateContext();
        Assert.False(await verify.StockItems.AnyAsync(s => s.ProductId == productId));
        Assert.False(await verify.StockMovements.AnyAsync(m => m.ProductId == productId));
    }
}
