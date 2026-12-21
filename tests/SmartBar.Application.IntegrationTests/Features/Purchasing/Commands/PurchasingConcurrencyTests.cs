using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SmartBar.Application.Features.CashRegister.Commands.OpenCashSession;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.Features.Catalog.Products.Commands.SetProductUnits;
using SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.AddPurchaseLine;
using SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.AddSupplierPayment;
using SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.CancelPurchaseOrder;
using SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.CreatePurchaseOrder;
using SmartBar.Application.Features.Purchasing.Suppliers.Commands.CreateSupplier;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Purchasing.Entities;
using SmartBar.Domain.Features.Purchasing.Enums;
using SmartBar.Domain.Features.Stock.Enums;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Application.IntegrationTests.Features.Purchasing.Commands;

/// <summary>
/// Rollback and races on purchase orders. <see cref="BeforeSaveInterceptor"/> saves another request
/// just before the tested one, which reproduces two requests that read the same order.
/// </summary>
[Collection(PostgresCollection.Name)]
public class PurchasingConcurrencyTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<Guid> SeedProduct(ProductType type = ProductType.Beverage)
    {
        using var ctx = Database.CreateContext();
        return await new CreateProductCommandHandler(ctx, Numbers(ctx)).Handle(new CreateProductCommand
        {
            Name = $"Produit-{Guid.NewGuid():N}",
            CategoryId = await SeedCategory($"Cat-{Guid.NewGuid():N}"),
            Type = type,
            SellingPrice = 3000,
            BaseUnit = UnitOfMeasure.Piece
        }, CancellationToken.None);
    }

    private async Task<Guid> SeedOrder()
    {
        using var ctx = Database.CreateContext();
        var supplierId = await new CreateSupplierCommandHandler(ctx)
            .Handle(new CreateSupplierCommand { Name = $"Fournisseur-{Guid.NewGuid():N}" }, CancellationToken.None);
        return await new CreatePurchaseOrderCommandHandler(ctx).Handle(
            new CreatePurchaseOrderCommand { SupplierId = supplierId, PurchaseDate = DateTime.UtcNow }, CancellationToken.None);
    }

    private static AddPurchaseLineCommand Line(Guid orderId, Guid productId, decimal quantity = 10,
        UnitOfMeasure unit = UnitOfMeasure.Piece, decimal unitPrice = 1000) => new()
    {
        PurchaseOrderId = orderId, ProductId = productId, Quantity = quantity, Unit = unit, UnitPrice = unitPrice
    };

    private static AddSupplierPaymentCommand Payment(Guid orderId, decimal amount, bool fromTill = false) => new()
    {
        PurchaseOrderId = orderId, Amount = amount, PaymentMethod = PaymentMethod.Cash,
        PaidAt = DateTime.UtcNow, PaidFromTill = fromTill
    };

    private async Task AddLine(ApplicationDbContext ctx, AddPurchaseLineCommand command)
        => await new AddPurchaseLineCommandHandler(ctx, StockFor(ctx)).Handle(command, CancellationToken.None);

    private async Task AddLine(AddPurchaseLineCommand command)
    {
        using var ctx = Database.CreateContext();
        await AddLine(ctx, command);
    }

    private static Task Pay(ApplicationDbContext ctx, AddSupplierPaymentCommand command)
        => new AddSupplierPaymentCommandHandler(ctx, CashRegisterFor(ctx), Cashier).Handle(command, CancellationToken.None);

    private async Task Pay(AddSupplierPaymentCommand command)
    {
        using var ctx = Database.CreateContext();
        await Pay(ctx, command);
    }

    private static Task Cancel(ApplicationDbContext ctx, Guid orderId)
        => new CancelPurchaseOrderCommandHandler(ctx, StockFor(ctx)).Handle(new CancelPurchaseOrderCommand(orderId), CancellationToken.None);

    private async Task Cancel(Guid orderId)
    {
        using var ctx = Database.CreateContext();
        await Cancel(ctx, orderId);
    }

    private async Task OpenTill(decimal openingFloat = 50_000)
    {
        using var ctx = Database.CreateContext();
        await new OpenCashSessionCommandHandler(ctx, User, new FixedTimeProvider(DayTimeUtc))
            .Handle(new OpenCashSessionCommand { OpeningFloat = openingFloat }, CancellationToken.None);
    }

    private ApplicationDbContext ContextSaving(Func<Task> meanwhile)
        => Database.CreateContext(new BeforeSaveInterceptor(meanwhile));

    private async Task<PurchaseOrder> Reload(Guid orderId)
    {
        using var ctx = Database.CreateContext();
        return await ctx.PurchaseOrders.Include(o => o.Lines).Include(o => o.Payments).SingleAsync(o => o.Id == orderId);
    }

    private async Task<decimal> StockOf(Guid productId)
    {
        using var ctx = Database.CreateContext();
        return await ctx.StockItems.Where(s => s.ProductId == productId).Select(s => s.QuantityOnHand).SingleOrDefaultAsync();
    }

    [Fact]
    public async Task TwoPayments_ReadingTheSameRemaining_OnlyOneIsSaved()
    {
        var orderId = await SeedOrder();
        await AddLine(Line(orderId, await SeedProduct()));

        using var ctx = ContextSaving(() => Pay(Payment(orderId, 6_000)));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Pay(ctx, Payment(orderId, 6_000)));

        var order = await Reload(orderId);
        Assert.Single(order.Payments);
        Assert.Equal(6_000, order.PaidAmount.Amount);
        Assert.Equal(4_000, order.RemainingAmount.Amount);
        Assert.Equal(PurchaseStatus.PartiallyPaid, order.Status);
    }

    [Fact]
    public async Task TwoPaymentsFromTill_OnlyOneLeavesTheTill()
    {
        var orderId = await SeedOrder();
        await AddLine(Line(orderId, await SeedProduct()));
        await OpenTill();

        using var ctx = ContextSaving(() => Pay(Payment(orderId, 6_000, fromTill: true)));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Pay(ctx, Payment(orderId, 6_000, fromTill: true)));

        using var verify = Database.CreateContext();
        var movement = Assert.Single(await verify.CashMovements.ToListAsync());
        Assert.Equal(6_000, movement.Amount);
        Assert.Single(await verify.SupplierPayments.ToListAsync());
    }

    [Fact]
    public async Task TwoLinesAddedTogether_SecondIsConflictAndTotalMatchesTheSavedLines()
    {
        var orderId = await SeedOrder();
        var productId = await SeedProduct();

        using var ctx = ContextSaving(() => AddLine(Line(orderId, productId, quantity: 10)));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => AddLine(ctx, Line(orderId, productId, quantity: 5)));

        var order = await Reload(orderId);
        Assert.Single(order.Lines);
        Assert.Equal(10_000, order.TotalAmount.Amount);
        Assert.Equal(10, await StockOf(productId));
    }

    [Fact]
    public async Task Cancel_WhileALineIsAdded_IsConflictAndTheStockStaysIn()
    {
        var orderId = await SeedOrder();
        var productId = await SeedProduct();
        await AddLine(Line(orderId, productId, quantity: 10));

        using var ctx = ContextSaving(() => AddLine(Line(orderId, productId, quantity: 5)));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Cancel(ctx, orderId));

        var order = await Reload(orderId);
        Assert.Equal(PurchaseStatus.Pending, order.Status);
        Assert.Equal(2, order.Lines.Count);
        Assert.Equal(15, await StockOf(productId));
    }

    [Fact]
    public async Task Cancel_WhileAPaymentIsSaved_IsConflictAndTheOrderStaysPaid()
    {
        var orderId = await SeedOrder();
        var productId = await SeedProduct();
        await AddLine(Line(orderId, productId));

        using var ctx = ContextSaving(() => Pay(Payment(orderId, 4_000)));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Cancel(ctx, orderId));

        var order = await Reload(orderId);
        Assert.Equal(PurchaseStatus.PartiallyPaid, order.Status);
        Assert.Equal(10, await StockOf(productId));
    }

    [Fact]
    public async Task Cancel_TakesTheReceivedStockBackOut()
    {
        var orderId = await SeedOrder();
        var bottleId = await SeedProduct();
        var cigarettesId = await SeedProduct(ProductType.Cigarette);
        using (var ctx = Database.CreateContext())
        {
            await new SetProductUnitsCommandHandler(ctx).Handle(new SetProductUnitsCommand
            {
                ProductId = cigarettesId,
                Units = [new ProductUnitInput(UnitOfMeasure.Pack, 20, 3800, null)]
            }, CancellationToken.None);
        }
        await AddLine(Line(orderId, bottleId, quantity: 12));
        await AddLine(Line(orderId, bottleId, quantity: 6));
        await AddLine(Line(orderId, cigarettesId, quantity: 2, unit: UnitOfMeasure.Pack, unitPrice: 3600));

        await Cancel(orderId);

        Assert.Equal(PurchaseStatus.Cancelled, (await Reload(orderId)).Status);
        Assert.Equal(0, await StockOf(bottleId));
        Assert.Equal(0, await StockOf(cigarettesId));
        using var verify = Database.CreateContext();
        var reversals = await verify.StockMovements
            .Where(m => m.ReferenceId == orderId && m.Direction == StockDirection.Out)
            .ToListAsync();
        Assert.Equal(2, reversals.Count);
        Assert.All(reversals, m =>
        {
            Assert.Equal(StockMovementType.Purchase, m.MovementType);
            Assert.Equal(nameof(PurchaseOrder), m.ReferenceType);
            Assert.Null(m.UnitValue);
        });
        Assert.Equal(18, reversals.Single(m => m.ProductId == bottleId).Quantity);
        Assert.Equal(40, reversals.Single(m => m.ProductId == cigarettesId).Quantity);
    }

    [Fact]
    public async Task Cancel_EmptyOrder_RecordsNoStockMovement()
    {
        var orderId = await SeedOrder();

        await Cancel(orderId);

        using var verify = Database.CreateContext();
        Assert.Empty(await verify.StockMovements.ToListAsync());
    }

    [Fact]
    public async Task Cancel_PaidOrder_IsRefusedAndWritesNothing()
    {
        var orderId = await SeedOrder();
        var productId = await SeedProduct();
        await AddLine(Line(orderId, productId));
        await Pay(Payment(orderId, 1_000));

        await Assert.ThrowsAsync<BuisnessRuleException>(() => Cancel(orderId));

        Assert.Equal(PurchaseStatus.PartiallyPaid, (await Reload(orderId)).Status);
        Assert.Equal(10, await StockOf(productId));
    }

    [Fact]
    public async Task Cancel_Twice_IsRefusedAndTheStockLeavesOnce()
    {
        var orderId = await SeedOrder();
        var productId = await SeedProduct();
        await AddLine(Line(orderId, productId));
        await Cancel(orderId);

        await Assert.ThrowsAsync<BuisnessRuleException>(() => Cancel(orderId));

        Assert.Equal(0, await StockOf(productId));
    }

    [Fact]
    public async Task CancelledOrder_RefusesLinesAndPaymentsAndWritesNothing()
    {
        var orderId = await SeedOrder();
        var productId = await SeedProduct();
        await AddLine(Line(orderId, productId));
        await Cancel(orderId);
        await OpenTill();

        await Assert.ThrowsAsync<BuisnessRuleException>(() => AddLine(Line(orderId, productId)));
        await Assert.ThrowsAsync<BuisnessRuleException>(() => Pay(Payment(orderId, 1_000, fromTill: true)));

        var order = await Reload(orderId);
        Assert.Equal(PurchaseStatus.Cancelled, order.Status);
        Assert.Single(order.Lines);
        Assert.Empty(order.Payments);
        Assert.Equal(0, await StockOf(productId));
        using var verify = Database.CreateContext();
        Assert.Empty(await verify.CashMovements.ToListAsync());
    }

    [Fact]
    public async Task Payment_AboveTheRemaining_IsRefusedAndWritesNothing()
    {
        var orderId = await SeedOrder();
        await AddLine(Line(orderId, await SeedProduct()));
        await OpenTill();

        await Assert.ThrowsAsync<BuisnessRuleException>(() => Pay(Payment(orderId, 10_001, fromTill: true)));

        var order = await Reload(orderId);
        Assert.Empty(order.Payments);
        Assert.Equal(PurchaseStatus.Pending, order.Status);
        using var verify = Database.CreateContext();
        Assert.Empty(await verify.CashMovements.ToListAsync());
    }

    [Fact]
    public async Task Payment_FromTill_MoreCashThanTheTillHolds_IsRefusedAndWritesNothing()
    {
        var orderId = await SeedOrder();
        await AddLine(Line(orderId, await SeedProduct()));
        await OpenTill(openingFloat: 5_000);

        await Assert.ThrowsAsync<BuisnessRuleException>(() => Pay(Payment(orderId, 6_000, fromTill: true)));

        Assert.Empty((await Reload(orderId)).Payments);
    }

    [Fact]
    public async Task PaymentFromTill_ByAStockManager_IsForbiddenAndWritesNothing_ButOutsideTheTillIsAllowed()
    {
        var orderId = await SeedOrder();
        await AddLine(Line(orderId, await SeedProduct()));
        await OpenTill();
        var stockManager = Substitute.For<SmartBar.Application.Common.Interfaces.IUser>();
        stockManager.Roles.Returns([nameof(SmartBar.Domain.Features.Users.Enums.UserRoles.StockManager)]);

        using (var ctx = Database.CreateContext())
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => new AddSupplierPaymentCommandHandler(ctx, CashRegisterFor(ctx), stockManager)
                .Handle(Payment(orderId, 1_000, fromTill: true), CancellationToken.None));
        using (var ctx = Database.CreateContext())
            await new AddSupplierPaymentCommandHandler(ctx, CashRegisterFor(ctx), stockManager)
                .Handle(Payment(orderId, 1_000, fromTill: false), CancellationToken.None);

        var payment = Assert.Single((await Reload(orderId)).Payments);
        Assert.False(payment.PaidFromTill);
        using var verify = Database.CreateContext();
        Assert.Empty(await verify.CashMovements.ToListAsync());
    }

    [Fact]
    public async Task AddLine_NotStockedProduct_IsRefusedAndWritesNothing()
    {
        var orderId = await SeedOrder();
        var snackId = await SeedProduct(ProductType.Snack);

        await Assert.ThrowsAsync<BuisnessRuleException>(() => AddLine(Line(orderId, snackId)));

        var order = await Reload(orderId);
        Assert.Empty(order.Lines);
        Assert.Equal(0, order.TotalAmount.Amount);
        using var verify = Database.CreateContext();
        Assert.Empty(await verify.StockMovements.ToListAsync());
    }

    [Fact]
    public async Task UnknownIds_AreNotFound()
    {
        var orderId = await SeedOrder();

        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => AddLine(Line(Guid.NewGuid(), Guid.NewGuid())));
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => AddLine(Line(orderId, Guid.NewGuid())));
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => Pay(Payment(Guid.NewGuid(), 1_000)));
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => Cancel(Guid.NewGuid()));
        using var ctx = Database.CreateContext();
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => new CreatePurchaseOrderCommandHandler(ctx)
            .Handle(new CreatePurchaseOrderCommand { SupplierId = Guid.NewGuid(), PurchaseDate = DateTime.UtcNow }, CancellationToken.None));
    }
}
