using SmartBar.Domain.Common;
using SmartBar.Domain.Features.Catalog.Enums;

namespace SmartBar.Domain.Features.Catalog.Entities;

/// <summary>
/// An alternative unit of a product (e.g. Pack = 20 pieces).
/// A null <see cref="SellingPrice"/> means the unit is only used for purchases (e.g. a crate).
/// </summary>
public class ProductUnit
{
    public UnitOfMeasure Unit { get; private set; }
    public decimal QuantityInBaseUnit { get; private set; }
    public decimal? SellingPrice { get; private set; }
    public decimal? NightPrice { get; private set; }

    public bool IsSellable => SellingPrice.HasValue;

    private ProductUnit() { }

    public static ProductUnit Create(
        UnitOfMeasure unit,
        decimal quantityInBaseUnit,
        decimal? sellingPrice = null,
        decimal? nightPrice = null)
    {
        Guard.AgainstInvalidEnum(unit, nameof(unit));

        if (quantityInBaseUnit <= 1)
            throw new ArgumentException("Quantity in base unit must be greater than 1.", nameof(quantityInBaseUnit));

        if (sellingPrice is not null)
            Guard.AgainstNegativeOrZero(sellingPrice.Value, nameof(sellingPrice));

        if (nightPrice is not null)
        {
            if (sellingPrice is null)
                throw new ArgumentException("A night price requires a selling price.", nameof(nightPrice));

            Guard.AgainstNegativeOrZero(nightPrice.Value, nameof(nightPrice));
        }

        return new ProductUnit
        {
            Unit = unit,
            QuantityInBaseUnit = quantityInBaseUnit,
            SellingPrice = sellingPrice,
            NightPrice = nightPrice
        };
    }
}
