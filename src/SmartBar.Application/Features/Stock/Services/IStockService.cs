using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Features.Stock.Entities;
using SmartBar.Domain.Features.Stock.Enums;

namespace SmartBar.Application.Features.Stock.Services;

/// <summary>
/// Single writer of stock: records a movement. Saving it also updates the product's stock snapshot
/// (StockItem), in the caller's transaction.
/// </summary>
public interface IStockService
{
    /// <param name="quantity">In the product's base unit.</param>
    /// <param name="unitCost">Cost per base unit, if known.</param>
    Task<StockMovement> RecordAsync(Guid productId, decimal quantity, StockDirection direction,
        StockMovementType type, string? referenceType, Guid? referenceId, Money? unitCost, string? notes,
        CancellationToken cancellationToken);
}
