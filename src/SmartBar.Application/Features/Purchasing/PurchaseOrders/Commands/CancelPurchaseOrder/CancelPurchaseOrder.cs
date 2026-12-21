using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Stock.Services;
using SmartBar.Domain.Features.Purchasing.Entities;
using SmartBar.Domain.Features.Stock.Enums;

namespace SmartBar.Application.Features.Purchasing.PurchaseOrders.Commands.CancelPurchaseOrder;

public record CancelPurchaseOrderCommand(Guid Id) : IRequest;

public class CancelPurchaseOrderCommandHandler(IApplicationDbContext context, IStockService stockService)
    : IRequestHandler<CancelPurchaseOrderCommand>
{
    public async Task Handle(CancelPurchaseOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await context.PurchaseOrders
            .Include(o => o.Payments)
            .Where(o => o.Id == request.Id)
            .SingleOrDefaultAsync(cancellationToken);

        Guard.Against.NotFound(request.Id, order);

        order.Cancel();

        var received = await context.StockMovements
            .Where(m => m.ReferenceType == nameof(PurchaseOrder)
                        && m.ReferenceId == order.Id
                        && m.MovementType == StockMovementType.Purchase
                        && m.Direction == StockDirection.In)
            .GroupBy(m => m.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(m => m.Quantity) })
            .ToListAsync(cancellationToken);

        foreach (var product in received)
            await stockService.RecordAsync(product.ProductId, product.Quantity, StockDirection.Out,
                StockMovementType.Purchase, nameof(PurchaseOrder), order.Id, unitCost: null,
                notes: "Purchase cancelled", cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
    }
}
