using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Features.CashRegister.Commands.CloseCashSession;
using SmartBar.Application.Features.CashRegister.Commands.OpenCashSession;
using SmartBar.Application.Features.CashRegister.Queries.GetCashSessionById;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderLine;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderPayment;
using SmartBar.Application.Features.Sales.Orders.Commands.CloseOrder;
using SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;
using SmartBar.Application.Features.Sales.Orders.Queries.GetOrderById;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Sales.Enums;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Application.IntegrationTests.Features.Sales.Commands;

/// <summary>A whole day at the bar: open the till, sell, take payments, close orders, close the till.</summary>
[Collection(PostgresCollection.Name)]
public class SalesDayWorkflowTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(DayTimeUtc);

    private static async Task<Guid> NewOrder(ApplicationDbContext ctx, string label, Guid productId, decimal quantity)
    {
        var orderId = await new CreateOrderCommandHandler(ctx, Numbers(ctx))
            .Handle(new CreateOrderCommand { Label = label }, CancellationToken.None);
        await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
            new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = quantity }, CancellationToken.None);
        return orderId;
    }

    private async Task Pay(Guid orderId, decimal amount, PaymentMethod method)
    {
        using var ctx = Database.CreateContext();
        await new AddOrderPaymentCommandHandler(ctx, CashRegisterFor(ctx), Clock).Handle(
            new AddOrderPaymentCommand { OrderId = orderId, Amount = amount, Method = method }, CancellationToken.None);
    }

    private async Task<CloseOrderResult> CloseOrder(CloseOrderCommand command)
    {
        using var ctx = Database.CreateContext();
        return await new CloseOrderCommandHandler(ctx, StockFor(ctx), Clock).Handle(command, CancellationToken.None);
    }

    [Fact]
    public async Task FullDay_PaidAndCreditOrders_TillBalances()
    {
        Guid sessionId, beerId, paidOrderId, creditOrderId;
        using (var ctx = Database.CreateContext())
        {
            sessionId = await new OpenCashSessionCommandHandler(ctx, User, Clock)
                .Handle(new OpenCashSessionCommand { OpeningFloat = 20_000 }, CancellationToken.None);
            beerId = await new CreateProductCommandHandler(ctx, Numbers(ctx)).Handle(new CreateProductCommand
            {
                Name = "THB", CategoryId = await SeedCategory(), Type = ProductType.Beverage,
                SellingPrice = 3000, BaseUnit = UnitOfMeasure.Bottle, LowStockThreshold = 5
            }, CancellationToken.None);
            paidOrderId = await NewOrder(ctx, "Table 2", beerId, 3);       // 9 000
            creditOrderId = await NewOrder(ctx, "Voiture rouge", beerId, 2); // 6 000
        }

        await Pay(paidOrderId, 5_000, PaymentMethod.Cash);
        await Pay(paidOrderId, 4_000, PaymentMethod.MobileMoney);
        await Pay(creditOrderId, 2_000, PaymentMethod.Cash);

        // The till cannot close while an order is open (§1.7).
        using (var ctx = Database.CreateContext())
        {
            await Assert.ThrowsAsync<BuisnessRuleException>(() => new CloseCashSessionCommandHandler(ctx, User, Approved(), Clock)
                .Handle(new CloseCashSessionCommand { Id = sessionId, CountedCash = 27_000 }, CancellationToken.None));
        }

        Assert.Equal(OrderOutcome.Paid, (await CloseOrder(new CloseOrderCommand { OrderId = paidOrderId })).Outcome);
        var credit = await CloseOrder(new CloseOrderCommand
        {
            OrderId = creditOrderId, NewCustomer = new NewCustomerInput("Rabe", null)
        });
        Assert.Equal(OrderOutcome.Credit, credit.Outcome);
        Assert.Equal(4_000, credit.RemainingAmount);

        using (var ctx = Database.CreateContext())
        {
            await new CloseCashSessionCommandHandler(ctx, User, Approved(), Clock)
                .Handle(new CloseCashSessionCommand { Id = sessionId, CountedCash = 26_500 }, CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        var session = await new GetCashSessionByIdQueryHandler(verify)
            .Handle(new GetCashSessionByIdQuery(sessionId), CancellationToken.None);
        Assert.Equal(27_000, session.Session.ExpectedCash);   // 20 000 + 5 000 + 2 000 in cash
        Assert.Equal(-500, session.Session.Variance);
        Assert.Equal(3, session.Movements.Count);

        Assert.Equal(-5, (await verify.StockItems.SingleAsync(s => s.ProductId == beerId)).QuantityOnHand);

        var paidOrder = await new GetOrderByIdQueryHandler(verify)
            .Handle(new GetOrderByIdQuery(paidOrderId), CancellationToken.None);
        Assert.Equal(OrderOutcome.Paid, paidOrder.Outcome);
        Assert.Equal(2, paidOrder.Payments.Count);
        Assert.All(paidOrder.Payments, p => Assert.Equal(sessionId, p.CashSessionId));
    }
}
