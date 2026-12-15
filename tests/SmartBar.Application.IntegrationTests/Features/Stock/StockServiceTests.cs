using Microsoft.EntityFrameworkCore;
using SmartBar.Application.IntegrationTests.Infrastructure;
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
}
