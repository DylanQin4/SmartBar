using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Features.CashRegister.Commands.OpenCashSession;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderLine;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderPayment;
using SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;
using SmartBar.Application.Features.Sales.Orders.Commands.RemoveOrderLine;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Catalog.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Sales.Commands;

[Collection(PostgresCollection.Name)]
public class OrderPaymentTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(DayTimeUtc);

    private async Task OpenTill(decimal openingFloat = 10_000)
    {
        using var ctx = Database.CreateContext();
        await new OpenCashSessionCommandHandler(ctx, User, Clock)
            .Handle(new OpenCashSessionCommand { OpeningFloat = openingFloat }, CancellationToken.None);
    }

    /// <summary>An open order with one line of 2 × 3 000 = 6 000 Ar.</summary>
    private async Task<(Guid OrderId, Guid LineId)> SeedOrder()
    {
        using var ctx = Database.CreateContext();
        var productId = await new CreateProductCommandHandler(ctx, Numbers(ctx)).Handle(new CreateProductCommand
        {
            Name = "THB", CategoryId = await SeedCategory(), Type = ProductType.Beverage,
            SellingPrice = 3000, BaseUnit = UnitOfMeasure.Bottle, LowStockThreshold = 5
        }, CancellationToken.None);

        var orderId = await new CreateOrderCommandHandler(ctx, Numbers(ctx))
            .Handle(new CreateOrderCommand { Label = "Table 2" }, CancellationToken.None);

        var lineId = await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
            new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = 2 }, CancellationToken.None);

        return (orderId, lineId);
    }

    private async Task<Guid> Pay(Guid orderId, decimal amount, PaymentMethod method = PaymentMethod.Cash)
    {
        using var ctx = Database.CreateContext();
        return await new AddOrderPaymentCommandHandler(ctx, CashRegisterFor(ctx), Clock).Handle(
            new AddOrderPaymentCommand { OrderId = orderId, Amount = amount, Method = method }, CancellationToken.None);
    }

    [Fact]
    public async Task CashAndMobileMoney_RecordPaymentsAndCashMovements()
    {
        await OpenTill(10_000);
        var (orderId, _) = await SeedOrder();

        var cashPaymentId = await Pay(orderId, 4_000);
        await Pay(orderId, 2_000, PaymentMethod.MobileMoney);

        using var verify = Database.CreateContext();
        var order = await verify.Orders.Include(o => o.Payments).SingleAsync(o => o.Id == orderId);
        Assert.Equal(6_000, order.PaidAmount.Amount);
        Assert.Equal(0, order.RemainingAmount.Amount);
        Assert.Equal(2, order.Payments.Count);

        var session = await verify.CashSessions.Include(s => s.Movements).SingleAsync();
        Assert.All(order.Payments, p => Assert.Equal(session.Id, p.CashSessionId));
        Assert.Equal(2, session.Movements.Count);
        Assert.All(session.Movements, m => Assert.Equal(CashMovementReason.OrderPayment, m.Reason));
        Assert.Contains(session.Movements, m => m.ReferenceId == cashPaymentId && m.Method == PaymentMethod.Cash);
        Assert.Equal(14_000, session.ExpectedCashNow()); // Mobile Money is not in the till
        Assert.Equal(2_000, session.MobileMoneyIn);
    }

    [Fact]
    public async Task WithoutOpenTill_IsRejected_AndNothingIsSaved()
    {
        var (orderId, _) = await SeedOrder();

        await Assert.ThrowsAsync<BuisnessRuleException>(() => Pay(orderId, 1_000));

        using var verify = Database.CreateContext();
        Assert.Equal(0, await verify.OrderPayments.CountAsync());
        Assert.Equal(0, (await verify.Orders.SingleAsync()).PaidAmount.Amount);
    }

    [Fact]
    public async Task AboveRemaining_IsRejected_AndNoCashIsRecorded()
    {
        await OpenTill();
        var (orderId, _) = await SeedOrder();

        await Assert.ThrowsAsync<BuisnessRuleException>(() => Pay(orderId, 6_001));

        using var verify = Database.CreateContext();
        Assert.Equal(0, await verify.CashMovements.CountAsync());
    }

    [Fact]
    public async Task RemoveLine_AfterPayment_IsRejected()
    {
        await OpenTill();
        var (orderId, lineId) = await SeedOrder();
        await Pay(orderId, 1_000);

        using var ctx = Database.CreateContext();
        await Assert.ThrowsAsync<BuisnessRuleException>(() =>
            new RemoveOrderLineCommandHandler(ctx, Approved()).Handle(new RemoveOrderLineCommand(orderId, lineId), CancellationToken.None));
    }

    [Fact]
    public async Task TwoPayments_Overlapping_CannotOverpayTheOrder()
    {
        var (orderId, _) = await SeedOrder();
        var sessionId = Guid.NewGuid();

        using var first = Database.CreateContext();
        using var second = Database.CreateContext();
        foreach (var ctx in new[] { first, second })
        {
            var order = await ctx.Orders.Include(o => o.Lines).Include(o => o.Payments).SingleAsync(o => o.Id == orderId);
            ctx.OrderPayments.Add(order.AddPayment(4_000, PaymentMethod.Cash, DayTimeUtc.UtcDateTime, sessionId));
        }

        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());

        using var verify = Database.CreateContext();
        Assert.Equal(4_000, (await verify.Orders.SingleAsync()).PaidAmount.Amount);
    }
}
