using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Catalog.ValueObjects;

namespace SmartBar.Domain.Tests.Features.Catalog.Entities;

public class ProductTests
{
    private static readonly Guid CategoryId = Guid.NewGuid();

    private static Product Cigarette() => Product.Create(
        "PRD-0001", "Boston", CategoryId, ProductType.Cigarette, UnitOfMeasure.Piece,
        new Money(200), nightPrice: new Money(250), lowStockThreshold: 20);

    private static Product Rum() => Product.Create(
        "PRD-0002", "Rhum Dzama", CategoryId, ProductType.Alcohol, UnitOfMeasure.Bottle,
        new Money(20000), null, 2, bottleVolumeMl: 1000, pourBottlePrice: new Money(26000));

    [Fact]
    public void Create_ValidProduct_SetsFieldsAndIsActive()
    {
        var product = Product.Create("PRD-0001", "  THB 65cl  ", CategoryId, ProductType.Beverage,
            UnitOfMeasure.Bottle, new Money(3000), null, 5, barcode: " 123 ");

        Assert.Equal("PRD-0001", product.Code);
        Assert.Equal("THB 65cl", product.Name);
        Assert.Equal("123", product.Barcode);
        Assert.Equal(CategoryId, product.CategoryId);
        Assert.True(product.IsActive);
        Assert.NotEqual(Guid.Empty, product.Id);
    }

    [Theory]
    [InlineData(ProductType.Beverage, true)]
    [InlineData(ProductType.Alcohol, true)]
    [InlineData(ProductType.Cigarette, true)]
    [InlineData(ProductType.Grocery, true)]
    [InlineData(ProductType.Snack, false)]
    [InlineData(ProductType.Deposit, false)]
    [InlineData(ProductType.Penalty, false)]
    public void IsStockable_DependsOnType(ProductType type, bool expected)
    {
        Assert.Equal(expected, Product.IsStockableType(type));
    }

    [Fact]
    public void Create_WithoutCategory_Throws()
    {
        Assert.Throws<ArgumentException>(() => Product.Create("PRD-0001", "X", Guid.Empty,
            ProductType.Beverage, UnitOfMeasure.Piece, new Money(1000), null, 0));
    }

    [Fact]
    public void Create_WithZeroPrice_Throws()
    {
        Assert.Throws<ArgumentException>(() => Product.Create("PRD-0001", "X", CategoryId,
            ProductType.Snack, UnitOfMeasure.Piece, new Money(0), null, 0));
    }

    [Fact]
    public void Create_Alcohol_RequiresBottleVolumeAndPourPrice()
    {
        Assert.Throws<ArgumentException>(() => Product.Create("PRD-0001", "Rhum", CategoryId,
            ProductType.Alcohol, UnitOfMeasure.Bottle, new Money(20000), null, 0,
            bottleVolumeMl: null, pourBottlePrice: new Money(26000)));

        Assert.Throws<ArgumentException>(() => Product.Create("PRD-0001", "Rhum", CategoryId,
            ProductType.Alcohol, UnitOfMeasure.Bottle, new Money(20000), null, 0,
            bottleVolumeMl: 1000, pourBottlePrice: null));
    }

    [Fact]
    public void Create_Alcohol_MustUseBottleBaseUnit()
    {
        Assert.Throws<ArgumentException>(() => Product.Create("PRD-0001", "Rhum", CategoryId,
            ProductType.Alcohol, UnitOfMeasure.Milliliter, new Money(20000), null, 0,
            bottleVolumeMl: 1000, pourBottlePrice: new Money(26000)));
    }

    [Fact]
    public void Create_NonAlcoholWithPourFields_Throws()
    {
        Assert.Throws<ArgumentException>(() => Product.Create("PRD-0001", "Coca", CategoryId,
            ProductType.Beverage, UnitOfMeasure.Bottle, new Money(2000), null, 0,
            bottleVolumeMl: 1000));
    }

    [Fact]
    public void Create_Alcohol_StoresPourFields()
    {
        var rum = Rum();

        Assert.Equal(1000, rum.BottleVolumeMl);
        Assert.Equal(26000, rum.PourBottlePrice!.Amount);
    }

    [Fact]
    public void ToBaseQuantity_UsesUnitConversion()
    {
        var product = Cigarette();
        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800)]);

        Assert.Equal(40, product.ToBaseQuantity(2, UnitOfMeasure.Pack));
        Assert.Equal(3, product.ToBaseQuantity(3, UnitOfMeasure.Piece));
    }

    [Fact]
    public void ToBaseQuantity_UnknownUnit_Throws()
    {
        Assert.Throws<BuisnessRuleException>(() => Cigarette().ToBaseQuantity(1, UnitOfMeasure.Crate));
    }

    [Fact]
    public void GetPrice_BaseUnit_DayAndNight()
    {
        var product = Cigarette();

        Assert.Equal((new Money(200), false), product.GetPrice(UnitOfMeasure.Piece, isNight: false));
        Assert.Equal((new Money(250), true), product.GetPrice(UnitOfMeasure.Piece, isNight: true));
    }

    [Fact]
    public void GetPrice_ReturnsCopy_NotTheProductsOwnedInstance()
    {
        // An owned Money shared by Product and OrderLine confuses EF Core change tracking.
        var product = Cigarette();

        Assert.NotSame(product.SellingPrice, product.GetPrice(UnitOfMeasure.Piece, false).Price);
        Assert.NotSame(product.NightPrice, product.GetPrice(UnitOfMeasure.Piece, true).Price);
    }

    [Fact]
    public void GetPrice_NightWithoutNightPrice_UsesNormalPrice()
    {
        var rum = Rum();

        Assert.Equal((new Money(20000), false), rum.GetPrice(UnitOfMeasure.Bottle, isNight: true));
    }

    [Fact]
    public void GetPrice_AlternativeUnit_UsesUnitPrices()
    {
        var product = Cigarette();
        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800, 4000)]);

        Assert.Equal((new Money(3800), false), product.GetPrice(UnitOfMeasure.Pack, isNight: false));
        Assert.Equal((new Money(4000), true), product.GetPrice(UnitOfMeasure.Pack, isNight: true));
    }

    [Fact]
    public void GetPrice_PurchaseOnlyUnit_Throws()
    {
        var product = Cigarette();
        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Crate, 200)]);

        Assert.Throws<BuisnessRuleException>(() => product.GetPrice(UnitOfMeasure.Crate, false));
        Assert.Equal(400, product.ToBaseQuantity(2, UnitOfMeasure.Crate));
    }

    [Fact]
    public void SetUnits_DuplicateUnit_Throws()
    {
        Assert.Throws<BuisnessRuleException>(() => Cigarette().SetUnits([
            ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800),
            ProductUnit.Create(UnitOfMeasure.Pack, 10, 2000)]));
    }

    [Fact]
    public void SetUnits_BaseUnit_Throws()
    {
        Assert.Throws<BuisnessRuleException>(() => Cigarette().SetUnits([
            ProductUnit.Create(UnitOfMeasure.Piece, 2, 400)]));
    }

    [Fact]
    public void Update_ChangingBaseUnitWhileUnitsDefined_Throws()
    {
        var product = Cigarette();
        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800)]);

        Assert.Throws<BuisnessRuleException>(() => product.Update("Boston", CategoryId,
            ProductType.Cigarette, UnitOfMeasure.Bottle, new Money(200), null, 0));
    }

    [Fact]
    public void Update_ToNonStockableTypeWhileUnitsDefined_Throws()
    {
        var product = Cigarette();
        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800)]);

        Assert.Throws<BuisnessRuleException>(() => product.Update("Boston", CategoryId,
            ProductType.Snack, UnitOfMeasure.Piece, new Money(200), null, 0));
    }

    [Fact]
    public void Update_SameStockUnitWhileUnitsDefined_Succeeds()
    {
        var product = Cigarette();
        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800)]);

        product.Update("Boston", CategoryId, ProductType.Grocery, UnitOfMeasure.Piece, new Money(250), null, 5);

        Assert.Equal(250, product.SellingPrice.Amount);
    }

    [Fact]
    public void Update_ToBaseUnitAlreadyDeclaredAsUnit_Throws()
    {
        var product = Cigarette();
        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800)]);

        Assert.Throws<BuisnessRuleException>(() => product.Update("Boston", CategoryId,
            ProductType.Cigarette, UnitOfMeasure.Pack, new Money(3800), null, 0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void ProductUnit_QuantityInBaseUnitNotAboveOne_Throws(decimal quantity)
    {
        Assert.Throws<ArgumentException>(() => ProductUnit.Create(UnitOfMeasure.Pack, quantity, 1000));
    }

    [Fact]
    public void ProductUnit_NightPriceWithoutSellingPrice_Throws()
    {
        Assert.Throws<ArgumentException>(() => ProductUnit.Create(UnitOfMeasure.Pack, 20, null, 4000));
    }

    [Fact]
    public void Deactivate_ThenActivate()
    {
        var product = Cigarette();

        product.Deactivate();
        Assert.False(product.IsActive);

        product.Activate();
        Assert.True(product.IsActive);
    }

    [Fact]
    public void SetUnits_ReplacesAllExistingUnits()
    {
        var product = Cigarette();
        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800, null)]);

        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Crate, 200, null, null)]);

        Assert.Equal(UnitOfMeasure.Crate, Assert.Single(product.Units).Unit);
    }

    [Fact]
    public void SetUnits_Empty_RemovesAllUnits()
    {
        var product = Cigarette();
        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800, null)]);

        product.SetUnits([]);

        Assert.Empty(product.Units);
    }

    [Fact]
    public void SetUnits_Invalid_KeepsTheExistingUnits()
    {
        var product = Cigarette();
        product.SetUnits([ProductUnit.Create(UnitOfMeasure.Pack, 20, 3800, null)]);

        Assert.Throws<BuisnessRuleException>(() => product.SetUnits(
            [ProductUnit.Create(UnitOfMeasure.Crate, 200, null, null), ProductUnit.Create(UnitOfMeasure.Crate, 400, null, null)]));

        Assert.Equal(UnitOfMeasure.Pack, Assert.Single(product.Units).Unit);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankBarcode_IsStoredAsNone(string? barcode)
    {
        var product = Product.Create("PRD-0003", "Savon", CategoryId, ProductType.Grocery, UnitOfMeasure.Piece,
            new Money(1000), null, 0, barcode);

        Assert.Null(product.Barcode);
    }

    [Fact]
    public void Create_TrimsNameAndBarcode()
    {
        var product = Product.Create("PRD-0003", "  Savon ", CategoryId, ProductType.Grocery, UnitOfMeasure.Piece,
            new Money(1000), null, 0, " 5901234123457 ");

        Assert.Equal("Savon", product.Name);
        Assert.Equal("5901234123457", product.Barcode);
    }
}
