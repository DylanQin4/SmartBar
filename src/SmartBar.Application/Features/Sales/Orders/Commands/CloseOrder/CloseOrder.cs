using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Stock.Services;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Features.CustomerCredits.Entities;
using SmartBar.Domain.Features.Customers.Entities;
using SmartBar.Domain.Features.Sales.Entities;
using SmartBar.Domain.Features.Sales.Enums;
using SmartBar.Domain.Features.Stock.Enums;

namespace SmartBar.Application.Features.Sales.Orders.Commands.CloseOrder;

public record CloseOrderCommand : IRequest<CloseOrderResult>
{
    public Guid OrderId { get; init; }

    /// <summary>Existing customer to attach. Exclusive with <see cref="NewCustomer"/>.</summary>
    public Guid? CustomerId { get; init; }

    /// <summary>Customer created on the spot (§4.2), in the same transaction.</summary>
    public NewCustomerInput? NewCustomer { get; init; }
}

public record NewCustomerInput(string DisplayName, string? PhoneNumber);

public record CloseOrderResult(
    OrderStatus Status,
    OrderOutcome Outcome,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    Guid? CustomerId,
    bool CustomerCreditCreated,
    Guid? CustomerCreditInvoiceId);

/// <summary>
/// Closes an order in one transaction (SPEC §5.3): attaches or creates the customer, sets Paid/Credit,
/// creates the customer credit invoice, and takes the sold stockable products out of stock.
/// </summary>
public class CloseOrderCommandHandler(IApplicationDbContext context, IStockService stock, TimeProvider timeProvider)
    : IRequestHandler<CloseOrderCommand, CloseOrderResult>
{
    public async Task<CloseOrderResult> Handle(CloseOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await context.Orders
            .Include(o => o.Lines)
            .Include(o => o.Payments)
            .SingleOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken);

        Guard.Against.NotFound(request.OrderId, order);

        await AttachCustomerAsync(order, request, cancellationToken);

        var outcome = order.Close(timeProvider.GetUtcNow().UtcDateTime);

        Guid? invoiceId = null;
        if (outcome == OrderOutcome.Credit)
        {
            var invoice = CustomerCreditInvoice.Create(order.Id, order.CustomerId!.Value, order.Number,
                order.TotalNet, order.PaidAmount, order.RemainingAmount);
            context.CustomerCreditInvoices.Add(invoice);
            invoiceId = invoice.Id;
        }

        await TakeSoldProductsOutOfStockAsync(order, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        return new CloseOrderResult(order.Status, outcome, order.TotalNet.Amount, order.PaidAmount.Amount,
            order.RemainingAmount.Amount, order.CustomerId, invoiceId is not null, invoiceId);
    }

    private async Task AttachCustomerAsync(Order order, CloseOrderCommand request, CancellationToken cancellationToken)
    {
        if (request.NewCustomer is not null)
        {
            var created = Customer.Create(request.NewCustomer.DisplayName, request.NewCustomer.PhoneNumber, notes: null);
            context.Customers.Add(created);
            order.AssignCustomer(created.Id);
            return;
        }

        // The customer already on the order only matters when a credit invoice is created:
        // a fully paid order closes even if that customer has been deactivated since.
        var customerId = request.CustomerId
            ?? (order.RemainingAmount.Amount > 0 ? order.CustomerId : null);
        if (customerId is null)
            return;

        var customer = await context.Customers.SingleOrDefaultAsync(c => c.Id == customerId.Value, cancellationToken);
        Guard.Against.NotFound(customerId.Value, customer);

        if (!customer.IsActive)
            throw new BuisnessRuleException($"Customer {customer.DisplayName} is inactive.");

        order.AssignCustomer(customer.Id);
    }

    /// <summary>
    /// One Sale movement per stockable line (snacks, deposits and penalties are not stocked).
    /// Stock may go negative (§11.4). Cost = last purchase cost per base unit, when known.
    /// </summary>
    private async Task TakeSoldProductsOutOfStockAsync(Order order, CancellationToken cancellationToken)
    {
        var productIds = order.Lines.Select(l => l.ProductId).Distinct().ToList();
        if (productIds.Count == 0)
            return;

        var products = await context.Products
            .Where(p => productIds.Contains(p.Id))
            .ToListAsync(cancellationToken);
        var stockableIds = products.Where(p => p.IsStockable).Select(p => p.Id).ToHashSet();
        if (stockableIds.Count == 0)
            return;

        var purchases = await context.StockMovements
            .Where(m => stockableIds.Contains(m.ProductId)
                        && m.MovementType == StockMovementType.Purchase
                        && m.Direction == StockDirection.In
                        && m.UnitValue != null
                        && !context.StockMovements.Any(r => r.ReferenceId == m.ReferenceId
                                                            && r.ProductId == m.ProductId
                                                            && r.MovementType == StockMovementType.Purchase
                                                            && r.Direction == StockDirection.Out))
            .OrderByDescending(m => m.Date)
            .Select(m => new { m.ProductId, Cost = m.UnitValue!.Amount })
            .ToListAsync(cancellationToken);
        var lastCost = purchases
            .GroupBy(p => p.ProductId)
            .ToDictionary(g => g.Key, g => g.First().Cost);

        foreach (var line in order.Lines.Where(l => stockableIds.Contains(l.ProductId)))
        {
            Money? unitCost = lastCost.TryGetValue(line.ProductId, out var cost) ? new Money(cost) : null;
            await stock.RecordAsync(line.ProductId, line.StockEquivalentQty, StockDirection.Out,
                StockMovementType.Sale, nameof(Order), order.Id, unitCost, notes: line.ProductName, cancellationToken);
        }
    }
}
