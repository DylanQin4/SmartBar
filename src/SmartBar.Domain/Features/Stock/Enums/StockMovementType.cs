namespace SmartBar.Domain.Features.Stock.Enums;

// Persisted as int: never reorder or reuse a value.
public enum StockMovementType
{
    Purchase = 0,
    Sale = 1,
    InternalConsumption = 2,
    Breakage = 3,
    Loss = 4,
    Expired = 5,
    InventoryAdjustment = 6,
    BottleOpened = 7
}
