using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.Tests.Common.Fixtures;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Catalog.ValueObjects;

namespace SmartBar.Application.Tests.Features.Catalog.Commands;

public class CreateProductValidatorTests
{
    private static readonly Category Drinks = Category.Create("Boissons");

    private readonly IApplicationDbContext _context;
    private readonly CreateProductCommandValidator _validator;

    public CreateProductValidatorTests()
    {
        var categories = DbSetOf(Drinks);
        var products = DbSetOf(Product.Create("PRD-0001", "THB", Drinks.Id,
            ProductType.Beverage, UnitOfMeasure.Bottle, new Money(3000), null, 0, barcode: "111"));

        _context = Substitute.For<IApplicationDbContext>();
        _context.Categories.Returns(categories);
        _context.Products.Returns(products);
        _validator = new CreateProductCommandValidator(_context);
    }

    private static DbSet<T> DbSetOf<T>(params T[] items) where T : class
    {
        var data = items.AsQueryable();
        var dbSet = Substitute.For<DbSet<T>, IQueryable<T>, IAsyncEnumerable<T>>();

        ((IQueryable<T>)dbSet).Provider.Returns(new TestAsyncQueryProvider<T>(data.Provider));
        ((IQueryable<T>)dbSet).Expression.Returns(data.Expression);
        ((IQueryable<T>)dbSet).ElementType.Returns(data.ElementType);
        ((IQueryable<T>)dbSet).GetEnumerator().Returns(_ => data.GetEnumerator());

        return dbSet;
    }

    private static CreateProductCommand ValidBeverage() => new()
    {
        Name = "Coca-Cola",
        CategoryId = Drinks.Id,
        Type = ProductType.Beverage,
        BaseUnit = UnitOfMeasure.Bottle,
        SellingPrice = 3000,
        LowStockThreshold = 5
    };

    private static CreateProductCommand ValidRum() => ValidBeverage() with
    {
        Name = "Rhum",
        Type = ProductType.Alcohol,
        BottleVolumeMl = 1000,
        PourBottlePrice = 26000
    };

    private async Task AssertInvalid(CreateProductCommand command, string property)
    {
        var result = await _validator.ValidateAsync(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == property);
    }

    [Fact]
    public async Task Validate_ValidBeverage_Succeeds()
        => Assert.True((await _validator.ValidateAsync(ValidBeverage())).IsValid);

    [Fact]
    public async Task Validate_ValidAlcohol_Succeeds()
        => Assert.True((await _validator.ValidateAsync(ValidRum())).IsValid);

    [Fact]
    public Task Validate_EmptyName_Fails() => AssertInvalid(ValidBeverage() with { Name = "" }, "Name");

    [Fact]
    public Task Validate_DuplicateName_Fails() => AssertInvalid(ValidBeverage() with { Name = "THB" }, "Name");

    [Fact]
    public Task Validate_DuplicateBarcode_Fails() => AssertInvalid(ValidBeverage() with { Barcode = "111" }, "Barcode");

    [Fact]
    public Task Validate_UnknownCategory_Fails() => AssertInvalid(ValidBeverage() with { CategoryId = Guid.NewGuid() }, "CategoryId");

    [Fact]
    public Task Validate_ZeroPrice_Fails() => AssertInvalid(ValidBeverage() with { SellingPrice = 0 }, "SellingPrice");

    [Fact]
    public Task Validate_NightPriceZero_Fails() => AssertInvalid(ValidBeverage() with { NightPrice = 0 }, "NightPrice");

    [Fact]
    public Task Validate_NegativeStockThreshold_Fails() => AssertInvalid(ValidBeverage() with { LowStockThreshold = -1 }, "LowStockThreshold");

    [Fact]
    public Task Validate_AlcoholWithoutVolume_Fails() => AssertInvalid(ValidRum() with { BottleVolumeMl = null }, "BottleVolumeMl");

    [Fact]
    public Task Validate_AlcoholWithoutPourPrice_Fails() => AssertInvalid(ValidRum() with { PourBottlePrice = null }, "PourBottlePrice");

    [Fact]
    public Task Validate_AlcoholNotInBottles_Fails() => AssertInvalid(ValidRum() with { BaseUnit = UnitOfMeasure.Milliliter }, "BaseUnit");

    [Fact]
    public Task Validate_BeverageWithPourPrice_Fails() => AssertInvalid(ValidBeverage() with { PourBottlePrice = 5000 }, "PourBottlePrice");
}
