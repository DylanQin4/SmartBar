using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Features.Stock.Entities;
using SmartBar.Domain.Features.Stock.Enums;

namespace SmartBar.Application.Features.Stock.Services;

/// <remarks>
/// Only the movement is added here. The stock snapshot (<see cref="StockItem"/>) is updated by the database
/// context when the movement is saved, atomically, so concurrent sales cannot lose an update.
/// </remarks>
public class StockService(IApplicationDbContext context) : IStockService
{
    public Task<StockMovement> RecordAsync(Guid productId, decimal quantity, StockDirection direction,
        StockMovementType type, string? referenceType, Guid? referenceId, Money? unitCost, string? notes,
        CancellationToken cancellationToken)
    {
        var movement = StockMovement.Create(productId, quantity, direction, type,
            referenceType, referenceId, unitCost, notes);
        context.StockMovements.Add(movement);
        return Task.FromResult(movement);
    }
}
