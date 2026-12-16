using Microsoft.EntityFrameworkCore;
using FluentValidation;
using NotFoundException = Ardalis.GuardClauses.NotFoundException;
using SmartBar.Application.Features.Customers.Commands.CreateCustomer;
using SmartBar.Application.Features.Customers.Commands.UpdateCustomer;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.Features.Sales.Orders.Commands.AddOrderLine;
using SmartBar.Application.Features.Sales.Orders.Commands.CloseOrder;
using SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;
using SmartBar.Application.Features.Sales.Orders.Commands.RemoveOrderLine;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Sales.Commands;

[Collection(PostgresCollection.Name)]
public class SalesWorkflowTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<Guid> SeedProduct()
    {
        using var ctx = Database.CreateContext();
        var handler = new CreateProductCommandHandler(ctx, Numbers(ctx));
        return await handler.Handle(
            new CreateProductCommand
            {
                Name = $"Produit-{Guid.NewGuid():N}",
                CategoryId = await SeedCategory($"Cat-{Guid.NewGuid():N}"),
                Type = ProductType.Beverage,
                SellingPrice = 3000,
                NightPrice = 3500,
                BaseUnit = UnitOfMeasure.Piece,
                LowStockThreshold = 5
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task CreateOrder_AddAndRemoveLine_DoesNotTouchStock()
    {
        Guid orderId;
        Guid productId = await SeedProduct();

        using (var ctx = Database.CreateContext())
        {
            orderId = await new CreateOrderCommandHandler(ctx, Numbers(ctx)).Handle(
                new CreateOrderCommand { Label = "Table 1" },
                CancellationToken.None);
        }

        Guid lineId;
        using (var ctx = Database.CreateContext())
        {
            lineId = await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
                new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = 2 },
                CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            await new RemoveOrderLineCommandHandler(ctx, Approved()).Handle(
                new RemoveOrderLineCommand(orderId, lineId),
                CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        Assert.Empty(await verify.StockMovements.ToListAsync());
        Assert.Empty(await verify.StockItems.ToListAsync());
    }

    [Fact]
    public async Task CreateOrder_SameLabelTwice_CreatesSeparateOrdersWithSequentialNumbers()
    {
        Guid firstId;
        Guid secondId;

        using (var ctx = Database.CreateContext())
        {
            var handler = new CreateOrderCommandHandler(ctx, Numbers(ctx));
            firstId = await handler.Handle(new CreateOrderCommand { Label = "Table 2" }, CancellationToken.None);
            secondId = await handler.Handle(new CreateOrderCommand { Label = "Table 2" }, CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        var first = await verify.Orders.SingleAsync(o => o.Id == firstId);
        var second = await verify.Orders.SingleAsync(o => o.Id == secondId);

        Assert.Equal("CMD-00001", first.Number);
        Assert.Equal("CMD-00002", second.Number);
        Assert.Equal("Table 2", first.Label);
        Assert.Equal("Table 2", second.Label);
    }

    [Fact]
    public async Task CreateOrder_WithoutLabel_Throws()
    {
        using var ctx = Database.CreateContext();

            await Assert.ThrowsAnyAsync<ArgumentException>(async () =>
                await new CreateOrderCommandHandler(ctx, Numbers(ctx)).Handle(
                new CreateOrderCommand { Label = "" },
                CancellationToken.None));
    }

    [Fact]
    public async Task CloseOrder_WithRemainingAmount_WithoutCustomer_Throws()
    {
        var productId = await SeedProduct();
        Guid orderId;

        using (var ctx = Database.CreateContext())
        {
            orderId = await new CreateOrderCommandHandler(ctx, Numbers(ctx)).Handle(
                new CreateOrderCommand { Label = "Voiture rouge" },
                CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
                new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = 1 },
                CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        await Assert.ThrowsAsync<BuisnessRuleException>(async () =>
            await new CloseOrderCommandHandler(verify, StockFor(verify), new FixedTimeProvider(DayTimeUtc)).Handle(
                new CloseOrderCommand { OrderId = orderId },
                CancellationToken.None));
    }

    [Fact]
    public async Task CloseOrder_WithRemainingAmount_AndActiveCustomer_CreatesCustomerCreditInvoice()
    {
        var productId = await SeedProduct();
        Guid customerId;
        Guid orderId;

        using (var ctx = Database.CreateContext())
        {
            customerId = await new CreateCustomerCommandHandler(ctx).Handle(
                new CreateCustomerCommand { DisplayName = "Rakoto", PhoneNumber = "0340000000" },
                CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            orderId = await new CreateOrderCommandHandler(ctx, Numbers(ctx)).Handle(
                new CreateOrderCommand { Label = "Voiture rouge" },
                CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
                new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = 1 },
                CancellationToken.None);
        }

        CloseOrderResult result;
        using (var ctx = Database.CreateContext())
        {
            result = await new CloseOrderCommandHandler(ctx, StockFor(ctx), new FixedTimeProvider(DayTimeUtc)).Handle(
                new CloseOrderCommand { OrderId = orderId, CustomerId = customerId },
                CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        var order = await verify.Orders.SingleAsync(x => x.Id == orderId);
        var invoice = await verify.CustomerCreditInvoices.SingleAsync(x => x.OrderId == orderId);

        Assert.True(result.CustomerCreditCreated);
        Assert.Equal(invoice.Id, result.CustomerCreditInvoiceId);
        Assert.Equal(customerId, order.CustomerId);
        Assert.Equal(order.TotalNet.Amount, invoice.RemainingAmount.Amount);
    }

    [Fact]
    public async Task CloseOrder_WithInactiveCustomer_Throws()
    {
        var productId = await SeedProduct();
        Guid customerId;
        Guid orderId;

        using (var ctx = Database.CreateContext())
        {
            customerId = await new CreateCustomerCommandHandler(ctx).Handle(
                new CreateCustomerCommand { DisplayName = "Rakoto" },
                CancellationToken.None);

            await new UpdateCustomerCommandHandler(ctx).Handle(
                new UpdateCustomerCommand { Id = customerId, DisplayName = "Rakoto", IsActive = false },
                CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            orderId = await new CreateOrderCommandHandler(ctx, Numbers(ctx)).Handle(
                new CreateOrderCommand { Label = "Walk-in" },
                CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
                new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = 1 },
                CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        await Assert.ThrowsAsync<BuisnessRuleException>(async () =>
            await new CloseOrderCommandHandler(verify, StockFor(verify), new FixedTimeProvider(DayTimeUtc)).Handle(
                new CloseOrderCommand { OrderId = orderId, CustomerId = customerId },
                CancellationToken.None));
    }

    [Fact]
    public async Task CloseOrder_WithUnknownCustomer_Throws()
    {
        var productId = await SeedProduct();
        Guid orderId;

        using (var ctx = Database.CreateContext())
        {
            orderId = await new CreateOrderCommandHandler(ctx, Numbers(ctx)).Handle(
                new CreateOrderCommand { Label = "Walk-in" },
                CancellationToken.None);
        }

        using (var ctx = Database.CreateContext())
        {
            await new AddOrderLineCommandHandler(ctx, DayPricing(ctx)).Handle(
                new AddOrderLineCommand { OrderId = orderId, ProductId = productId, Quantity = 1 },
                CancellationToken.None);
        }

        using var verify = Database.CreateContext();
        await Assert.ThrowsAsync<NotFoundException>(async () =>
            await new CloseOrderCommandHandler(verify, StockFor(verify), new FixedTimeProvider(DayTimeUtc)).Handle(
                new CloseOrderCommand { OrderId = orderId, CustomerId = Guid.NewGuid() },
                CancellationToken.None));
    }

    [Fact]
    public async Task CreateOrder_Concurrently_AllNumbersAreUnique()
    {
        // Each request has its own DbContext, like concurrent HTTP requests.
        var tasks = Enumerable.Range(1, 20).Select(async i =>
        {
            await using var ctx = Database.CreateContext();
            return await new CreateOrderCommandHandler(ctx, Numbers(ctx)).Handle(
                new CreateOrderCommand { Label = $"Table {i}" }, CancellationToken.None);
        });

        await Task.WhenAll(tasks);

        using var verify = Database.CreateContext();
        var numbers = await verify.Orders.Select(o => o.Number).ToListAsync();
        Assert.Equal(20, numbers.Count);
        Assert.Equal(20, numbers.Distinct().Count());
    }
}
