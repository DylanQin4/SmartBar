using SmartBar.Application.Features.Catalog.Categories.Commands.CreateCategory;
using SmartBar.Application.Features.Catalog.Products.Commands.UpdateProduct;
using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Features.Catalog.Categories.Commands.DeleteCategory;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.Features.Catalog.Products.Commands.SetProductUnits;
using SmartBar.Application.Features.Catalog.Products.Queries.GetProducts;
using SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.AddPurchaseLine;
using SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.CreatePurchaseOrder;
using SmartBar.Application.Features.Purchasing.Suppliers.Commands.CreateSupplier;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderLine;
using SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Sales.Enums;
using SmartBar.Domain.Features.Settings.Entities;

namespace SmartBar.Application.IntegrationTests.Features.Catalog.Commands;

[Collection(PostgresCollection.Name)]
public class CatalogWorkflowTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<Guid> CreateProduct(Guid categoryId, string name, ProductType type = ProductType.Cigarette)
    {
        using var ctx = Database.CreateContext();
        return await new CreateProductCommandHandler(ctx, Numbers(ctx)).Handle(new CreateProductCommand
        {
            Name = name,
            CategoryId = categoryId,
            Type = type,
            BaseUnit = UnitOfMeasure.Piece,
            SellingPrice = 200,
            NightPrice = 250,
            LowStockThreshold = 20
        }, CancellationToken.None);
    }

    private async Task<Guid> CreateCigarettesWithPack()
    {
        var productId = await CreateProduct(await SeedCategory("Cigarettes"), "Boston");

        using var ctx = Database.CreateContext();
        await new SetProductUnitsCommandHandler(ctx).Handle(new SetProductUnitsCommand
        {
            ProductId = productId,
            Units = [new ProductUnitInput(UnitOfMeasure.Pack, 20, 3800, 4500)]
        }, CancellationToken.None);

        return productId;
    }

    private async Task<Guid> CreatePurchaseOrder()
    {
        using var ctx = Database.CreateContext();
        var supplierId = await new CreateSupplierCommandHandler(ctx).Handle(
            new CreateSupplierCommand { Name = "Grossiste" }, CancellationToken.None);
        return await new CreatePurchaseOrderCommandHandler(ctx).Handle(
            new CreatePurchaseOrderCommand { SupplierId = supplierId, PurchaseDate = DateTime.UtcNow },
            CancellationToken.None);
    }

    private async Task<Guid> CreateOrder()
    {
        using var ctx = Database.CreateContext();
        return await new CreateOrderCommandHandler(ctx, Numbers(ctx)).Handle(
            new CreateOrderCommand { Label = "Comptoir" }, CancellationToken.None);
    }

    [Fact]
    public async Task CreateProduct_GeneratesSequentialCodes()
    {
        var categoryId = await SeedCategory();
        await CreateProduct(categoryId, "A");
        await CreateProduct(categoryId, "B");

        using var verify = Database.CreateContext();
        var codes = await verify.Products.OrderBy(p => p.Code).Select(p => p.Code).ToListAsync();
        Assert.Equal(["PRD-0001", "PRD-0002"], codes);
    }

    [Fact]
    public async Task CreateProduct_Concurrently_AllCodesAreUnique()
    {
        var categoryId = await SeedCategory();

        await Task.WhenAll(Enumerable.Range(1, 20).Select(i => CreateProduct(categoryId, $"Produit {i}")));

        using var verify = Database.CreateContext();
        var codes = await verify.Products.Select(p => p.Code).ToListAsync();
        Assert.Equal(20, codes.Distinct().Count());
    }

    [Fact]
    public async Task PurchasePack_AddsPiecesToStock_WithUnitCostPerPiece()
    {
        var productId = await CreateCigarettesWithPack();
        var purchaseId = await CreatePurchaseOrder();

        using (var ctx = Database.CreateContext())
        {
            await new AddPurchaseLineCommandHandler(ctx, StockFor(ctx)).Handle(new AddPurchaseLineCommand
            {
                PurchaseOrderId = purchaseId,
                ProductId = productId,
                Quantity = 1,
                Unit = UnitOfMeasure.Pack,
                UnitPrice = 3600
            }, CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        var stock = await verify.StockItems.SingleAsync(s => s.ProductId == productId);
        var movement = await verify.StockMovements.SingleAsync(m => m.ProductId == productId);
        Assert.Equal(20, stock.QuantityOnHand);
        Assert.Equal(20, movement.Quantity);
        Assert.Equal(180, movement.UnitValue!.Amount);
    }

    [Fact]
    public async Task AddOrderLine_PackAndPieces_UsesUnitPricesAndBaseQuantities()
    {
        var productId = await CreateCigarettesWithPack();
        var orderId = await CreateOrder();

        using (var ctx = Database.CreateContext())
        {
            var handler = new AddOrderLineCommandHandler(ctx, DayPricing(ctx));
            await handler.Handle(new AddOrderLineCommand
                { OrderId = orderId, ProductId = productId, Quantity = 1, Unit = UnitOfMeasure.Pack }, CancellationToken.None);
            await handler.Handle(new AddOrderLineCommand
                { OrderId = orderId, ProductId = productId, Quantity = 3 }, CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        var order = await verify.Orders.Include(o => o.Lines).SingleAsync(o => o.Id == orderId);
        Assert.Equal(3800 + 3 * 200, order.TotalNet.Amount);
        Assert.Contains(order.Lines, l => l.Unit == UnitOfMeasure.Pack && l.StockEquivalentQty == 20);
        Assert.Contains(order.Lines, l => l.Unit == UnitOfMeasure.Piece && l.StockEquivalentQty == 3);
        Assert.All(order.Lines, l => Assert.Equal(PriceType.Normal, l.PriceType));
    }

    [Fact]
    public async Task AddOrderLine_InUnitNotSold_IsBusinessRuleViolation()
    {
        var productId = await CreateCigarettesWithPack();
        var orderId = await CreateOrder();

        using var ctx = Database.CreateContext();
        await Assert.ThrowsAsync<BuisnessRuleException>(() => new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
            new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = 1, Unit = UnitOfMeasure.Crate },
            CancellationToken.None));
    }

    [Fact]
    public async Task UpdateProduct_ChangingBaseUnitAfterSale_IsRejected()
    {
        var categoryId = await SeedCategory();
        var productId = await CreateProduct(categoryId, "Savon", ProductType.Grocery);
        var orderId = await CreateOrder();
        using (var ctx = Database.CreateContext())
        {
            await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
                new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = 2 }, CancellationToken.None);
        }

        using var update = Database.CreateContext();
        await Assert.ThrowsAsync<BuisnessRuleException>(() => new UpdateProductCommandHandler(update).Handle(
            new UpdateProductCommand
            {
                Id = productId, Name = "Savon", CategoryId = categoryId, Type = ProductType.Grocery,
                BaseUnit = UnitOfMeasure.Pack, SellingPrice = 500
            }, CancellationToken.None));
    }

    [Fact]
    public async Task CreateCategory_NameDifferingOnlyBySpaces_FailsValidation()
    {
        await SeedCategory("Bières");

        using var ctx = Database.CreateContext();
        var result = await new CreateCategoryCommandValidator(ctx).ValidateAsync(new CreateCategoryCommand { Name = " Bières " });

        Assert.Contains(result.Errors, e => e.ErrorCode == "Unique");
    }

    [Fact]
    public async Task SetProductUnits_ChangeExistingUnitPrice_AddAndRemoveUnits()
    {
        var productId = await CreateCigarettesWithPack(); // Pack = 20 @ 3800

        using (var ctx = Database.CreateContext())
        {
            await new SetProductUnitsCommandHandler(ctx).Handle(new SetProductUnitsCommand
            {
                ProductId = productId,
                Units = [new ProductUnitInput(UnitOfMeasure.Pack, 20, 4000, null), new ProductUnitInput(UnitOfMeasure.Crate, 200, null, null)]
            }, CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            await new SetProductUnitsCommandHandler(ctx).Handle(new SetProductUnitsCommand
            {
                ProductId = productId,
                Units = [new ProductUnitInput(UnitOfMeasure.Pack, 10, 2000, null)]
            }, CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        var pack = Assert.Single((await verify.Products.SingleAsync(p => p.Id == productId)).Units);
        Assert.Equal(UnitOfMeasure.Pack, pack.Unit);
        Assert.Equal(10, pack.QuantityInBaseUnit);
        Assert.Equal(2000, pack.SellingPrice);
        Assert.Null(pack.NightPrice);
    }

    [Fact]
    public async Task AddOrderLine_AtNight_UsesNightPrice()
    {
        var productId = await CreateCigarettesWithPack();
        var orderId = await CreateOrder();

        using (var ctx = Database.CreateContext())
        {
            await new AddOrderLineCommandHandler(ctx, NightPricingAt(ctx, NightTimeUtc)).Handle(new AddOrderLineCommand
                { OrderId = orderId, ProductId = productId, Quantity = 1, Unit = UnitOfMeasure.Pack }, CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        var line = (await verify.Orders.Include(o => o.Lines).SingleAsync(o => o.Id == orderId)).Lines.Single();
        Assert.Equal(4500, line.UnitPrice.Amount);
        Assert.Equal(PriceType.Night, line.PriceType);
    }

    [Fact]
    public async Task AddOrderLine_UsesNightHourFromSettings()
    {
        var productId = await CreateCigarettesWithPack();
        var orderId = await CreateOrder();

        // 09:00 UTC = 12:00 local: day by default, night if the window starts at 11:00.
        using (var ctx = Database.CreateContext())
        {
            var settings = await ctx.AppSettings.SingleAsync(s => s.Id == AppSettings.SingletonId);
            settings.Update(new TimeOnly(11, 0), new TimeOnly(13, 0), AppSettings.DefaultTimeZoneId);
            await ctx.SaveChangesAsync();
        }

        using (var ctx = Database.CreateContext())
        {
            await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(new AddOrderLineCommand
                { OrderId = orderId, ProductId = productId, Quantity = 1 }, CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        var line = (await verify.Orders.Include(o => o.Lines).SingleAsync(o => o.Id == orderId)).Lines.Single();
        Assert.Equal(250, line.UnitPrice.Amount);
    }

    [Fact]
    public async Task PurchaseSnack_IsRejected()
    {
        var snackId = await CreateProduct(await SeedCategory("Snacks"), "Sambos", ProductType.Snack);
        var purchaseId = await CreatePurchaseOrder();

        using var ctx = Database.CreateContext();
        await Assert.ThrowsAsync<BuisnessRuleException>(() => new AddPurchaseLineCommandHandler(ctx, StockFor(ctx)).Handle(
            new AddPurchaseLineCommand
            {
                PurchaseOrderId = purchaseId, ProductId = snackId, Quantity = 1,
                Unit = UnitOfMeasure.Piece, UnitPrice = 500
            }, CancellationToken.None));
    }

    [Fact]
    public async Task DeleteCategory_UsedByProduct_IsRejected()
    {
        var categoryId = await SeedCategory();
        await CreateProduct(categoryId, "Boston");

        using var ctx = Database.CreateContext();
        await Assert.ThrowsAsync<ConflictException>(() =>
            new DeleteCategoryCommandHandler(ctx).Handle(new DeleteCategoryCommand(categoryId), CancellationToken.None));
    }

    [Fact]
    public async Task GetProducts_SearchByNameCodeOrBarcode()
    {
        var categoryId = await SeedCategory();
        await CreateProduct(categoryId, "Boston Rouge");
        await CreateProduct(categoryId, "Gauloises");

        using var ctx = Database.CreateContext();
        var handler = new GetProductsQueryHandler(ctx);

        Assert.Single(await handler.Handle(new GetProductsQuery(Search: "boston"), CancellationToken.None));
        Assert.Equal("Gauloises",
            (await handler.Handle(new GetProductsQuery(Search: "PRD-0002"), CancellationToken.None)).Single().Name);
    }
}
