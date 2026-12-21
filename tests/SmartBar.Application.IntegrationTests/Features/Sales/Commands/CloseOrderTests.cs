using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Features.CashRegister.Commands.OpenCashSession;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.Features.Catalog.Products.Commands.SetProductUnits;
using SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.AddPurchaseLine;
using SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.CreatePurchaseOrder;
using SmartBar.Application.Features.Purchasing.Suppliers.Commands.CreateSupplier;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderLine;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderPayment;
using SmartBar.Application.Features.Sales.Orders.Commands.CloseOrder;
using SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;
using SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.CancelPurchaseOrder;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Purchasing.Constants;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Customers.Entities;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Sales.Enums;
using SmartBar.Domain.Features.Stock.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Sales.Commands;

[Collection(PostgresCollection.Name)]
public class CloseOrderTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(DayTimeUtc);

    private async Task<Guid> CreateProduct(string name, ProductType type, decimal price)
    {
        using var ctx = Database.CreateContext();
        return await new CreateProductCommandHandler(ctx, Numbers(ctx)).Handle(new CreateProductCommand
        {
            Name = name, CategoryId = await SeedCategory($"Cat-{name}"), Type = type,
            SellingPrice = price, BaseUnit = UnitOfMeasure.Piece, LowStockThreshold = 5
        }, CancellationToken.None);
    }

    /// <summary>Cigarettes sold by the piece (200) or by the pack of 20 (3 800); one pack bought at 3 600.</summary>
    private async Task<Guid> CigarettesInStock()
    {
        var productId = await CreateProduct("Boston", ProductType.Cigarette, 200);

        using var ctx = Database.CreateContext();
        await new SetProductUnitsCommandHandler(ctx).Handle(new SetProductUnitsCommand
        {
            ProductId = productId,
            Units = [new ProductUnitInput(UnitOfMeasure.Pack, 20, 3800, null)]
        }, CancellationToken.None);

        var supplierId = await new CreateSupplierCommandHandler(ctx).Handle(
            new CreateSupplierCommand { Name = "Grossiste" }, CancellationToken.None);
        var purchaseId = await new CreatePurchaseOrderCommandHandler(ctx).Handle(
            new CreatePurchaseOrderCommand { SupplierId = supplierId, PurchaseDate = DayTimeUtc.UtcDateTime },
            CancellationToken.None);
        await new AddPurchaseLineCommandHandler(ctx, StockFor(ctx)).Handle(new AddPurchaseLineCommand
        {
            PurchaseOrderId = purchaseId, ProductId = productId, Quantity = 1, Unit = UnitOfMeasure.Pack, UnitPrice = 3600
        }, CancellationToken.None);

        return productId;
    }

    private async Task<Guid> NewOrder(params (Guid ProductId, decimal Quantity, UnitOfMeasure? Unit)[] lines)
    {
        using var ctx = Database.CreateContext();
        var orderId = await new CreateOrderCommandHandler(ctx, Numbers(ctx))
            .Handle(new CreateOrderCommand { Label = "Table 2" }, CancellationToken.None);

        foreach (var (productId, quantity, unit) in lines)
            await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
                new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = quantity, Unit = unit },
                CancellationToken.None);

        return orderId;
    }

    private async Task Pay(Guid orderId, decimal amount, PaymentMethod method = PaymentMethod.Cash)
    {
        using var ctx = Database.CreateContext();
        await new AddOrderPaymentCommandHandler(ctx, CashRegisterFor(ctx), Clock).Handle(
            new AddOrderPaymentCommand { OrderId = orderId, Amount = amount, Method = method }, CancellationToken.None);
    }

    private async Task OpenTill()
    {
        using var ctx = Database.CreateContext();
        await new OpenCashSessionCommandHandler(ctx, User, Clock)
            .Handle(new OpenCashSessionCommand { OpeningFloat = 10_000 }, CancellationToken.None);
    }

    private async Task<CloseOrderResult> Close(CloseOrderCommand command)
    {
        using var ctx = Database.CreateContext();
        return await new CloseOrderCommandHandler(ctx, StockFor(ctx), Clock).Handle(command, CancellationToken.None);
    }

    [Fact]
    public async Task FullyPaid_IsPaid_AndOnlyStockableLinesLeaveStock()
    {
        var cigarettesId = await CigarettesInStock();                          // 20 pieces in stock
        var snackId = await CreateProduct("Mofo gasy", ProductType.Snack, 500);   // not stocked
        var orderId = await NewOrder((cigarettesId, 1, UnitOfMeasure.Pack), (cigarettesId, 3, null), (snackId, 2, null));
        await OpenTill();
        await Pay(orderId, 3800 + 600 + 1000);

        var result = await Close(new CloseOrderCommand { OrderId = orderId });

        Assert.Equal(OrderOutcome.Paid, result.Outcome);
        Assert.False(result.CustomerCreditCreated);

        using var verify = Database.CreateContext();
        var order = await verify.Orders.SingleAsync(o => o.Id == orderId);
        Assert.Equal(OrderStatus.Closed, order.Status);
        Assert.Equal(OrderOutcome.Paid, order.Outcome);
        Assert.Equal(DayTimeUtc.UtcDateTime, order.ClosedAt);

        // 20 bought − 20 (pack) − 3 pieces = −3: negative stock is allowed (§11.4).
        Assert.Equal(-3, (await verify.StockItems.SingleAsync(s => s.ProductId == cigarettesId)).QuantityOnHand);
        Assert.False(await verify.StockItems.AnyAsync(s => s.ProductId == snackId));

        var sales = await verify.StockMovements.Where(m => m.MovementType == StockMovementType.Sale).ToListAsync();
        Assert.Equal(2, sales.Count);
        Assert.All(sales, m =>
        {
            Assert.Equal(orderId, m.ReferenceId);
            Assert.Equal(StockDirection.Out, m.Direction);
            Assert.Equal(180, m.UnitValue!.Amount); // last purchase cost: 3 600 / 20
        });
    }

    [Fact]
    public async Task SaleCost_IgnoresACancelledPurchase()
    {
        var cigarettesId = await CigarettesInStock();
        using (var ctx = Database.CreateContext())
        {
            var purchaseId = await new CreatePurchaseOrderCommandHandler(ctx).Handle(
                new CreatePurchaseOrderCommand { SupplierId = SupplierDefaults.WalkInId, PurchaseDate = DayTimeUtc.UtcDateTime },
                CancellationToken.None);
            await new AddPurchaseLineCommandHandler(ctx, StockFor(ctx)).Handle(new AddPurchaseLineCommand
            {
                PurchaseOrderId = purchaseId, ProductId = cigarettesId, Quantity = 1, Unit = UnitOfMeasure.Pack, UnitPrice = 9000
            }, CancellationToken.None);
            await new CancelPurchaseOrderCommandHandler(ctx, StockFor(ctx))
                .Handle(new CancelPurchaseOrderCommand(purchaseId), CancellationToken.None);
        }
        var orderId = await NewOrder((cigarettesId, 1, null));
        await OpenTill();
        await Pay(orderId, 200);

        await Close(new CloseOrderCommand { OrderId = orderId });

        using var verify = Database.CreateContext();
        var sale = await verify.StockMovements.SingleAsync(m => m.MovementType == StockMovementType.Sale);
        Assert.Equal(180, sale.UnitValue!.Amount);
        Assert.Equal(19, (await verify.StockItems.SingleAsync(s => s.ProductId == cigarettesId)).QuantityOnHand);
    }

    [Fact]
    public async Task PartlyPaid_WithNewCustomer_IsCredit_AndCreatesCustomerAndInvoice()
    {
        var snackId = await CreateProduct("Mofo gasy", ProductType.Snack, 500);
        var orderId = await NewOrder((snackId, 4, null));
        await OpenTill();
        await Pay(orderId, 500);

        var result = await Close(new CloseOrderCommand
        {
            OrderId = orderId,
            NewCustomer = new NewCustomerInput("  Rabe  ", "0340000000")
        });

        Assert.Equal(OrderOutcome.Credit, result.Outcome);
        Assert.True(result.CustomerCreditCreated);
        Assert.Equal(1500, result.RemainingAmount);

        using var verify = Database.CreateContext();
        var customer = await verify.Customers.SingleAsync();
        Assert.Equal("Rabe", customer.DisplayName);
        Assert.Equal(customer.Id, result.CustomerId);
        var invoice = await verify.CustomerCreditInvoices.SingleAsync();
        Assert.Equal(result.CustomerCreditInvoiceId, invoice.Id);
        Assert.Equal(customer.Id, invoice.CustomerId);
        Assert.Equal(1500, invoice.RemainingAmount.Amount);
    }

    [Fact]
    public async Task EmptyOrder_CanBeClosed()
    {
        var orderId = await NewOrder();

        var result = await Close(new CloseOrderCommand { OrderId = orderId });

        Assert.Equal(OrderOutcome.Paid, result.Outcome);
        Assert.Equal(0, result.TotalAmount);
    }

    [Fact]
    public async Task PaymentDuringClose_CannotBothSucceed()
    {
        var snackId = await CreateProduct("Mofo gasy", ProductType.Snack, 500);
        var orderId = await NewOrder((snackId, 2, null));

        using var closing = Database.CreateContext();
        using var paying = Database.CreateContext();
        var toClose = await closing.Orders.Include(o => o.Lines).Include(o => o.Payments).SingleAsync(o => o.Id == orderId);
        var toPay = await paying.Orders.Include(o => o.Lines).Include(o => o.Payments).SingleAsync(o => o.Id == orderId);

        toClose.AssignCustomer(Guid.NewGuid());
        toClose.Close(DayTimeUtc.UtcDateTime);
        paying.OrderPayments.Add(toPay.AddPayment(1000, PaymentMethod.Cash, DayTimeUtc.UtcDateTime, Guid.NewGuid()));

        await closing.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => paying.SaveChangesAsync());
    }

    /// <summary>An order of one snack (500) for a customer, who is deactivated after <paramref name="paid"/> is paid.</summary>
    private async Task<(Guid OrderId, Guid CustomerId)> OrderForCustomerDeactivatedSince(decimal paid)
    {
        var snackId = await CreateProduct("Mofo gasy", ProductType.Snack, 500);
        var customer = Customer.Create("Rakoto", null, null);
        Guid orderId;
        using (var ctx = Database.CreateContext())
        {
            ctx.Customers.Add(customer);
            await ctx.SaveChangesAsync();
            orderId = await new CreateOrderCommandHandler(ctx, Numbers(ctx))
                .Handle(new CreateOrderCommand { Label = "Table 3", CustomerId = customer.Id }, CancellationToken.None);
            await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
                new AddOrderLineCommand { OrderId = orderId, ProductId = snackId, Quantity = 1 }, CancellationToken.None);
        }

        if (paid > 0)
        {
            await OpenTill();
            await Pay(orderId, paid);
        }

        using (var ctx = Database.CreateContext())
        {
            var saved = await ctx.Customers.SingleAsync(c => c.Id == customer.Id);
            saved.Update(saved.DisplayName, null, null, isActive: false);
            await ctx.SaveChangesAsync();
        }

        return (orderId, customer.Id);
    }

    [Fact]
    public async Task FullyPaid_WithCustomerDeactivatedSince_StillCloses()
    {
        var (orderId, customerId) = await OrderForCustomerDeactivatedSince(paid: 500);

        var result = await Close(new CloseOrderCommand { OrderId = orderId });

        Assert.Equal(OrderOutcome.Paid, result.Outcome);
        Assert.Equal(customerId, result.CustomerId);
    }

    [Fact]
    public async Task NotFullyPaid_WithCustomerDeactivatedSince_IsRejected()
    {
        var (orderId, _) = await OrderForCustomerDeactivatedSince(paid: 0);

        await Assert.ThrowsAsync<BuisnessRuleException>(() => Close(new CloseOrderCommand { OrderId = orderId }));
    }
}
