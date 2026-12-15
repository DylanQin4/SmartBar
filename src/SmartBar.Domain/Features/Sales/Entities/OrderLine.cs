using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Common;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Domain.Features.Sales.Entities;

public class OrderLine : BaseEntity
{
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public UnitOfMeasure Unit { get; private set; }
    public decimal Quantity { get; private set; }
    public Money UnitPrice { get; private set; } = null!;
    public PriceType PriceType { get; private set; }
    public decimal StockEquivalentQty { get; private set; }
    public Money LineTotal { get; private set; } = null!;
    public bool IsConsumed { get; private set; }
    public decimal ConsumedAmountAr { get; private set; }
    public decimal ConsumedVolumeMl { get; private set; }
    public DateTime AddedAt { get; private set; }

    private OrderLine() { }

    internal static OrderLine Create(
        Guid productId,
        string productName,
        UnitOfMeasure unit,
        decimal quantity,
        Money unitPrice,
        PriceType priceType,
        decimal stockEquivalentQty)
    {
        Guard.AgainstNegativeOrZero(quantity, nameof(quantity));
        Guard.AgainstNullOrEmpty(productName, nameof(productName));
        Guard.AgainstInvalidEnum(unit, nameof(unit));
        Guard.AgainstNegativeOrZero(stockEquivalentQty, nameof(stockEquivalentQty));

        return new OrderLine
        {
            Id = Guid.NewGuid(),
            ProductId = productId,
            ProductName = productName.Trim(),
            Unit = unit,
            Quantity = quantity,
            UnitPrice = unitPrice,
            PriceType = priceType,
            StockEquivalentQty = stockEquivalentQty,
            LineTotal = unitPrice * quantity,
            IsConsumed = false,
            ConsumedAmountAr = 0,
            ConsumedVolumeMl = 0,
            AddedAt = DateTime.UtcNow
        };
    }
}
