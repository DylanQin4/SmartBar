using SmartBar.Domain.Common;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Catalog.ValueObjects;

namespace SmartBar.Domain.Features.Catalog.Entities;

public class Product : AggregateRoot
{
    public const int NameMaxLength = 200;
    public const int CodeMaxLength = 20;
    public const int BarcodeMaxLength = 50;

    private readonly List<ProductUnit> _units = new();

    public string Code { get; private set; } = null!;
    public string? Barcode { get; private set; }
    public string Name { get; private set; } = null!;
    public Guid CategoryId { get; private set; }
    public ProductType Type { get; private set; }
    public UnitOfMeasure BaseUnit { get; private set; }
    public Money SellingPrice { get; private set; } = null!;
    public Money? NightPrice { get; private set; }
    public int LowStockThreshold { get; private set; }
    public bool IsActive { get; private set; }

    // Alcohol only (pour sales, BUISNESS_RULES §8)
    public int? BottleVolumeMl { get; private set; }
    public Money? PourBottlePrice { get; private set; }

    public IReadOnlyList<ProductUnit> Units => _units.AsReadOnly();

    public bool IsStockable => IsStockableType(Type);

    private Product() { }

    /// <summary>Formats a sequence value as a product code: 1 → PRD-0001.</summary>
    public static string FormatCode(long sequenceValue) => $"PRD-{sequenceValue:0000}";

    public static bool IsStockableType(ProductType type)
        => type is not (ProductType.Snack or ProductType.Deposit or ProductType.Penalty);

    public static Product Create(
        string code,
        string name,
        Guid categoryId,
        ProductType type,
        UnitOfMeasure baseUnit,
        Money sellingPrice,
        Money? nightPrice,
        int lowStockThreshold,
        string? barcode = null,
        int? bottleVolumeMl = null,
        Money? pourBottlePrice = null)
    {
        Guard.AgainstNullOrEmpty(code, nameof(code));
        if (code.Length > CodeMaxLength)
            throw new ArgumentException($"Code cannot exceed {CodeMaxLength} characters.", nameof(code));

        var product = new Product
        {
            Id = Guid.NewGuid(),
            Code = code,
            IsActive = true
        };

        product.Update(name, categoryId, type, baseUnit, sellingPrice, nightPrice,
            lowStockThreshold, barcode, bottleVolumeMl, pourBottlePrice);

        return product;
    }

    public void Update(
        string name,
        Guid categoryId,
        ProductType type,
        UnitOfMeasure baseUnit,
        Money sellingPrice,
        Money? nightPrice,
        int lowStockThreshold,
        string? barcode = null,
        int? bottleVolumeMl = null,
        Money? pourBottlePrice = null)
    {
        Guard.AgainstNullOrEmpty(name, nameof(name));
        if (name.Trim().Length > NameMaxLength)
            throw new ArgumentException($"Name cannot exceed {NameMaxLength} characters.", nameof(name));

        if (categoryId == Guid.Empty)
            throw new ArgumentException("Category is required.", nameof(categoryId));

        Guard.AgainstInvalidEnum(type, nameof(type));
        Guard.AgainstInvalidEnum(baseUnit, nameof(baseUnit));
        Guard.AgainstNull(sellingPrice, nameof(sellingPrice));
        Guard.AgainstNegativeOrZero(sellingPrice.Amount, nameof(sellingPrice));

        if (nightPrice is not null)
            Guard.AgainstNegativeOrZero(nightPrice.Amount, nameof(nightPrice));

        Guard.AgainstNegative(lowStockThreshold, nameof(lowStockThreshold));

        barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim();
        if (barcode?.Length > BarcodeMaxLength)
            throw new ArgumentException($"Barcode cannot exceed {BarcodeMaxLength} characters.", nameof(barcode));

        if (type == ProductType.Alcohol)
        {
            if (baseUnit != UnitOfMeasure.Bottle)
                throw new ArgumentException("Alcohol products must use Bottle as base unit.", nameof(baseUnit));

            if (bottleVolumeMl is null or <= 0)
                throw new ArgumentException("Bottle volume is required for alcohol products.", nameof(bottleVolumeMl));

            if (pourBottlePrice is null)
                throw new ArgumentException("Pour bottle price is required for alcohol products.", nameof(pourBottlePrice));

            Guard.AgainstNegativeOrZero(pourBottlePrice.Amount, nameof(pourBottlePrice));
        }
        else if (bottleVolumeMl is not null || pourBottlePrice is not null)
        {
            throw new ArgumentException("Bottle volume and pour bottle price are only allowed for alcohol products.");
        }

        // Unit quantities are expressed in the base unit: they would silently become wrong.
        if (_units.Count > 0 && ChangesStockUnit(type, baseUnit))
            throw new BuisnessRuleException("The base unit or stock tracking cannot change while units are defined. Remove the units first.");

        if (_units.Any(u => u.Unit == baseUnit))
            throw new BuisnessRuleException("The base unit cannot also be declared as an alternative unit.");

        Name = name.Trim();
        CategoryId = categoryId;
        Type = type;
        BaseUnit = baseUnit;
        SellingPrice = sellingPrice;
        NightPrice = nightPrice;
        LowStockThreshold = lowStockThreshold;
        Barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim();
        BottleVolumeMl = bottleVolumeMl;
        PourBottlePrice = pourBottlePrice;
    }

    /// <summary>
    /// True if updating to <paramref name="type"/>/<paramref name="baseUnit"/> changes the unit stock is
    /// counted in, or whether the product is stocked at all. Not allowed once quantities exist in that unit.
    /// </summary>
    public bool ChangesStockUnit(ProductType type, UnitOfMeasure baseUnit)
        => baseUnit != BaseUnit || IsStockableType(type) != IsStockable;

    public void SetUnits(IEnumerable<ProductUnit> units)
    {
        var list = units.ToList();

        if (list.Any(u => u.Unit == BaseUnit))
            throw new BuisnessRuleException("The base unit cannot also be declared as an alternative unit.");

        if (list.GroupBy(u => u.Unit).Any(g => g.Count() > 1))
            throw new BuisnessRuleException("Each unit can only be declared once.");

        _units.Clear();
        _units.AddRange(list);
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>Converts a quantity expressed in <paramref name="unit"/> into the base (stock) unit.</summary>
    public decimal ToBaseQuantity(decimal quantity, UnitOfMeasure unit)
        => quantity * GetQuantityInBaseUnit(unit);

    public decimal GetQuantityInBaseUnit(UnitOfMeasure unit)
    {
        if (unit == BaseUnit)
            return 1;

        var productUnit = _units.SingleOrDefault(u => u.Unit == unit)
            ?? throw new BuisnessRuleException($"Unit {unit} is not defined for product {Name}.");

        return productUnit.QuantityInBaseUnit;
    }

    /// <summary>
    /// Returns the price of one <paramref name="unit"/>. The night price is used when
    /// <paramref name="isNight"/> is true and a night price exists for that unit.
    /// </summary>
    public (Money Price, bool IsNightPrice) GetPrice(UnitOfMeasure unit, bool isNight)
    {
        if (unit == BaseUnit)
        {
            // Return copies: an owned Money instance must never be shared between two entities (EF Core).
            return isNight && NightPrice is not null
                ? (new Money(NightPrice.Amount, NightPrice.Currency), true)
                : (new Money(SellingPrice.Amount, SellingPrice.Currency), false);
        }

        var productUnit = _units.SingleOrDefault(u => u.Unit == unit)
            ?? throw new BuisnessRuleException($"Unit {unit} is not defined for product {Name}.");

        if (!productUnit.IsSellable)
            throw new BuisnessRuleException($"Product {Name} is not sold by {unit}.");

        return isNight && productUnit.NightPrice is not null
            ? (new Money(productUnit.NightPrice.Value, SellingPrice.Currency), true)
            : (new Money(productUnit.SellingPrice!.Value, SellingPrice.Currency), false);
    }
}
