using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SmartBar.Application.Common.Security;
using SmartBar.Application.Features.CashRegister.Commands.OpenCashSession;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.Features.Catalog.Products.Commands.DeactivateProduct;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderLine;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderPayment;
using SmartBar.Application.Features.Sales.Orders.Commands.CloseOrder;
using SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;
using SmartBar.Application.Features.Sales.Orders.Commands.RemoveOrderLine;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Features.CustomerCredits.Entities;
using SmartBar.Domain.Features.Customers.Entities;
using SmartBar.Domain.Features.Sales.Entities;
using SmartBar.Domain.Features.Sales.Enums;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Application.IntegrationTests.Features.Sales.Commands;

/// <summary>
/// Rollback and races on orders. <see cref="BeforeSaveInterceptor"/> saves another request just before
/// the tested one, as if both had read the order at the same time.
/// </summary>
[Collection(PostgresCollection.Name)]
public class SalesConcurrencyTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(DayTimeUtc);

    private async Task<Guid> SeedProduct(decimal price = 3000)
    {
        using var ctx = Database.CreateContext();
        return await new CreateProductCommandHandler(ctx, Numbers(ctx)).Handle(new CreateProductCommand
        {
            Name = $"Produit-{Guid.NewGuid():N}", CategoryId = await SeedCategory($"Cat-{Guid.NewGuid():N}"),
            Type = ProductType.Beverage, SellingPrice = price, BaseUnit = UnitOfMeasure.Bottle
        }, CancellationToken.None);
    }

    private async Task<Guid> NewOrder(Guid? customerId = null)
    {
        using var ctx = Database.CreateContext();
        return await new CreateOrderCommandHandler(ctx, Numbers(ctx))
            .Handle(new CreateOrderCommand { Label = "Table 2", CustomerId = customerId }, CancellationToken.None);
    }

    private static Task<Guid> AddLine(ApplicationDbContext ctx, Guid orderId, Guid productId, decimal quantity = 1)
        => new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
            new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = quantity }, CancellationToken.None);

    private async Task<Guid> AddLine(Guid orderId, Guid productId, decimal quantity = 1)
    {
        using var ctx = Database.CreateContext();
        return await AddLine(ctx, orderId, productId, quantity);
    }

    private static Task<Guid> Pay(ApplicationDbContext ctx, Guid orderId, decimal amount)
        => new AddOrderPaymentCommandHandler(ctx, CashRegisterFor(ctx), Clock).Handle(
            new AddOrderPaymentCommand { OrderId = orderId, Amount = amount, Method = PaymentMethod.Cash }, CancellationToken.None);

    private async Task<Guid> Pay(Guid orderId, decimal amount)
    {
        using var ctx = Database.CreateContext();
        return await Pay(ctx, orderId, amount);
    }

    private static Task<CloseOrderResult> Close(ApplicationDbContext ctx, CloseOrderCommand command)
        => new CloseOrderCommandHandler(ctx, StockFor(ctx), Clock).Handle(command, CancellationToken.None);

    private async Task<CloseOrderResult> Close(Guid orderId)
    {
        using var ctx = Database.CreateContext();
        return await Close(ctx, new CloseOrderCommand { OrderId = orderId });
    }

    private static Task Remove(ApplicationDbContext ctx, Guid orderId, Guid lineId, IApprovalService? approval = null)
        => new RemoveOrderLineCommandHandler(ctx, approval ?? Approved())
            .Handle(new RemoveOrderLineCommand(orderId, lineId), CancellationToken.None);

    private async Task<Guid> OpenTill()
    {
        using var ctx = Database.CreateContext();
        return await new OpenCashSessionCommandHandler(ctx, User, Clock)
            .Handle(new OpenCashSessionCommand { OpeningFloat = 10_000 }, CancellationToken.None);
    }

    private ApplicationDbContext ContextSaving(Func<Task> meanwhile)
        => Database.CreateContext(new BeforeSaveInterceptor(meanwhile));

    private async Task<Order> Reload(Guid orderId)
    {
        using var ctx = Database.CreateContext();
        return await ctx.Orders.Include(o => o.Lines).Include(o => o.Payments).SingleAsync(o => o.Id == orderId);
    }

    [Fact]
    public async Task TwoLinesAddedTogether_SecondIsConflictAndTheTotalMatchesTheSavedLines()
    {
        var productId = await SeedProduct();
        var orderId = await NewOrder();

        using var ctx = ContextSaving(() => AddLine(orderId, productId, 2));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => AddLine(ctx, orderId, productId, 5));

        var order = await Reload(orderId);
        Assert.Single(order.Lines);
        Assert.Equal(6_000, order.TotalNet.Amount);
    }

    [Fact]
    public async Task Close_WhileALineIsAdded_IsConflictAndNothingLeavesStock()
    {
        var productId = await SeedProduct();
        var orderId = await NewOrder();
        await AddLine(orderId, productId);
        await OpenTill();
        await Pay(orderId, 3_000);

        using var ctx = ContextSaving(() => AddLine(orderId, productId));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Close(ctx, new CloseOrderCommand { OrderId = orderId }));

        var order = await Reload(orderId);
        Assert.Equal(OrderStatus.Open, order.Status);
        Assert.Equal(2, order.Lines.Count);
        using var verify = Database.CreateContext();
        Assert.Empty(await verify.StockMovements.ToListAsync());
    }

    [Fact]
    public async Task TwoClosesTogether_StockLeavesOnceAndOneInvoice()
    {
        var productId = await SeedProduct();
        Guid customerId;
        using (var ctx = Database.CreateContext())
        {
            var customer = Customer.Create("Rakoto", null, null);
            ctx.Customers.Add(customer);
            await ctx.SaveChangesAsync();
            customerId = customer.Id;
        }
        var orderId = await NewOrder(customerId);
        await AddLine(orderId, productId, 2);

        using (var ctx = ContextSaving(() => Close(orderId)))
        {
            var error = await Record.ExceptionAsync(() => Close(ctx, new CloseOrderCommand { OrderId = orderId }));
            Assert.True(error is DbUpdateConcurrencyException or ConflictException, error?.ToString());
        }

        using var verify = Database.CreateContext();
        Assert.Single(await verify.CustomerCreditInvoices.ToListAsync());
        var sale = Assert.Single(await verify.StockMovements.ToListAsync());
        Assert.Equal(2, sale.Quantity);
    }

    [Fact]
    public async Task Close_InvoiceSaveFails_RollsBackTheOrderTheStockAndTheNewCustomer()
    {
        var productId = await SeedProduct();
        var orderId = await NewOrder();
        await AddLine(orderId, productId, 2);
        var invoiceSavedMeanwhile = new BeforeSaveInterceptor(async () =>
        {
            using var other = Database.CreateContext();
            var someone = Customer.Create("Autre", null, null);
            other.Customers.Add(someone);
            other.CustomerCreditInvoices.Add(CustomerCreditInvoice.Create(orderId, someone.Id, "CMD-99999",
                new Money(6_000), Money.Zero(), new Money(6_000)));
            await other.SaveChangesAsync();
        });

        using (var ctx = Database.CreateContext(invoiceSavedMeanwhile))
            await Assert.ThrowsAsync<ConflictException>(() => Close(ctx, new CloseOrderCommand
            {
                OrderId = orderId, NewCustomer = new NewCustomerInput("Rabe", null)
            }));

        var order = await Reload(orderId);
        Assert.Equal(OrderStatus.Open, order.Status);
        Assert.Null(order.CustomerId);
        Assert.Null(order.Outcome);
        using var verify = Database.CreateContext();
        Assert.Empty(await verify.StockMovements.ToListAsync());
        Assert.Empty(await verify.StockItems.ToListAsync());
        Assert.False(await verify.Customers.AnyAsync(c => c.DisplayName == "Rabe"));
    }

    [Fact]
    public async Task RemoveLine_WhileAPaymentIsSaved_IsConflictAndTheLineStays()
    {
        var productId = await SeedProduct();
        var orderId = await NewOrder();
        var lineId = await AddLine(orderId, productId);
        await OpenTill();

        using (var ctx = ContextSaving(() => Pay(orderId, 1_000)))
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Remove(ctx, orderId, lineId));

        var order = await Reload(orderId);
        Assert.Single(order.Lines);
        Assert.Equal(1_000, order.PaidAmount.Amount);
    }

    [Fact]
    public async Task RemoveLine_ApprovalRefused_KeepsTheLine()
    {
        var orderId = await NewOrder();
        var lineId = await AddLine(orderId, await SeedProduct());
        var refused = Substitute.For<IApprovalService>();
        refused.ApproveAsync(Arg.Any<ApprovalCredentials?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ForbiddenAccessException("Approval refused."));

        using (var ctx = Database.CreateContext())
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => Remove(ctx, orderId, lineId, refused));

        var order = await Reload(orderId);
        Assert.Single(order.Lines);
        Assert.Equal(3_000, order.TotalNet.Amount);
    }

    [Fact]
    public async Task Payment_WhileTheTillIsClosed_IsConflictAndNoPaymentIsSaved()
    {
        var orderId = await NewOrder();
        await AddLine(orderId, await SeedProduct());
        var sessionId = await OpenTill();
        var closeTill = new BeforeSaveInterceptor(async () =>
        {
            using var other = Database.CreateContext();
            var session = await other.CashSessions.Include(s => s.Movements).SingleAsync(s => s.Id == sessionId);
            session.Close(10_000, null, DayTimeUtc.UtcDateTime);
            await other.SaveChangesAsync();
        });

        using (var ctx = Database.CreateContext(closeTill))
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Pay(ctx, orderId, 3_000));

        var order = await Reload(orderId);
        Assert.Empty(order.Payments);
        Assert.Equal(0, order.PaidAmount.Amount);
        using var verify = Database.CreateContext();
        Assert.Empty(await verify.CashMovements.ToListAsync());
    }

    [Fact]
    public async Task ClosedOrder_RefusesLinesPaymentsRemovalAndASecondClose()
    {
        var productId = await SeedProduct();
        var orderId = await NewOrder();
        var lineId = await AddLine(orderId, productId);
        await OpenTill();
        await Pay(orderId, 3_000);
        await Close(orderId);

        await Assert.ThrowsAsync<BuisnessRuleException>(() => AddLine(orderId, productId));
        await Assert.ThrowsAsync<BuisnessRuleException>(() => Pay(orderId, 1_000));
        await Assert.ThrowsAsync<BuisnessRuleException>(() => Close(orderId));
        using (var ctx = Database.CreateContext())
            await Assert.ThrowsAsync<BuisnessRuleException>(() => Remove(ctx, orderId, lineId));

        var order = await Reload(orderId);
        Assert.Single(order.Lines);
        Assert.Single(order.Payments);
        using var verify = Database.CreateContext();
        Assert.Single(await verify.StockMovements.ToListAsync());
        Assert.Single(await verify.CashMovements.ToListAsync());
    }

    [Fact]
    public async Task InactiveProductOrCustomer_AreRefusedAndWriteNothing()
    {
        var productId = await SeedProduct();
        using (var ctx = Database.CreateContext())
            await new DeactivateProductCommandHandler(ctx).Handle(new DeactivateProductCommand(productId), CancellationToken.None);
        Guid customerId;
        using (var ctx = Database.CreateContext())
        {
            var customer = Customer.Create("Rakoto", null, null);
            customer.Update("Rakoto", null, null, isActive: false);
            ctx.Customers.Add(customer);
            await ctx.SaveChangesAsync();
            customerId = customer.Id;
        }
        var orderId = await NewOrder();

        await Assert.ThrowsAsync<BuisnessRuleException>(() => AddLine(orderId, productId));
        await Assert.ThrowsAsync<BuisnessRuleException>(() => NewOrder(customerId));

        using var verify = Database.CreateContext();
        Assert.Single(await verify.Orders.ToListAsync());
        Assert.Empty(await verify.OrderLines.ToListAsync());
    }

    [Fact]
    public async Task UnknownIds_AreNotFound()
    {
        var orderId = await NewOrder();
        var productId = await SeedProduct();
        await OpenTill();

        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => AddLine(Guid.NewGuid(), productId));
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => AddLine(orderId, Guid.NewGuid()));
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => Pay(Guid.NewGuid(), 1_000));
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => Close(Guid.NewGuid()));
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => NewOrder(Guid.NewGuid()));
        using var ctx = Database.CreateContext();
        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => Remove(ctx, Guid.NewGuid(), Guid.NewGuid()));
    }
}
