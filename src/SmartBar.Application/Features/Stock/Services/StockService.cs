using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Features.Stock.Entities;
using SmartBar.Domain.Features.Stock.Enums;

namespace SmartBar.Application.Features.Stock.Services;

public class StockService(IApplicationDbContext context) : IStockService
{
    public async Task<StockMovement> RecordAsync(Guid productId, decimal quantity, StockDirection direction,
        StockMovementType type, string? referenceType, Guid? referenceId, Money? unitCost, string? notes,
        CancellationToken cancellationToken)
    {
        var movement = StockMovement.Create(productId, quantity, direction, type,
            referenceType, referenceId, unitCost, notes);
        context.StockMovements.Add(movement);

        // Look in the change tracker first: the item may have been created earlier in this same transaction.
        var stockItem = context.StockItems.Local.SingleOrDefault(s => s.ProductId == productId)
            ?? await context.StockItems.SingleOrDefaultAsync(s => s.ProductId == productId, cancellationToken);

        if (stockItem is null)
        {
            stockItem = StockItem.Create(productId);
            context.StockItems.Add(stockItem);
        }

        stockItem.ApplyMovement(quantity, direction);
        return movement;
    }
}
