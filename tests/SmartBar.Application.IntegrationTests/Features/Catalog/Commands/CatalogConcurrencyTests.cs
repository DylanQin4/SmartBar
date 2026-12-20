using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Features.Catalog.Categories.Commands.CreateCategory;
using SmartBar.Application.Features.Catalog.Categories.Commands.DeleteCategory;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Catalog.ValueObjects;

namespace SmartBar.Application.IntegrationTests.Features.Catalog.Commands;

/// <summary>
/// Races the validators cannot see: two requests pass the same check, then the database decides.
/// Handlers are called directly (no validator) to reach the database constraint.
/// </summary>
[Collection(PostgresCollection.Name)]
public class CatalogConcurrencyTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static CreateProductCommand ProductCommand(Guid categoryId, string name, string? barcode = null) => new()
    {
        Name = name,
        Barcode = barcode,
        CategoryId = categoryId,
        Type = ProductType.Grocery,
        BaseUnit = UnitOfMeasure.Piece,
        SellingPrice = 1000
    };

    private async Task<Guid> CreateProduct(Guid categoryId, string name, string? barcode = null)
    {
        using var ctx = Database.CreateContext();
        return await new CreateProductCommandHandler(ctx, Numbers(ctx))
            .Handle(ProductCommand(categoryId, name, barcode), CancellationToken.None);
    }

    [Fact]
    public async Task CreateCategory_SameNameSavedMeanwhile_IsConflictAndKeepsOneRow()
    {
        await SeedCategory("Bières");

        using var ctx = Database.CreateContext();
        var conflict = await Assert.ThrowsAsync<ConflictException>(() => new CreateCategoryCommandHandler(ctx)
            .Handle(new CreateCategoryCommand { Name = "Bières" }, CancellationToken.None));

        Assert.Equal("A Category with this Name already exists.", conflict.Message);
        Assert.IsType<DbUpdateException>(conflict.InnerException);
        using var verify = Database.CreateContext();
        Assert.Equal(1, await verify.Categories.CountAsync(c => c.Name == "Bières"));
    }

    [Fact]
    public async Task CreateProduct_SameNameSavedMeanwhile_IsConflictAndWritesNothing()
    {
        var categoryId = await SeedCategory();
        await CreateProduct(categoryId, "Savon");

        using var ctx = Database.CreateContext();
        var conflict = await Assert.ThrowsAsync<ConflictException>(() => new CreateProductCommandHandler(ctx, Numbers(ctx))
            .Handle(ProductCommand(categoryId, "Savon"), CancellationToken.None));

        Assert.Equal("A Product with this Name already exists.", conflict.Message);
        using var verify = Database.CreateContext();
        Assert.Equal(1, await verify.Products.CountAsync());
    }

    [Fact]
    public async Task CreateProduct_SameBarcodeSavedMeanwhile_IsConflict()
    {
        var categoryId = await SeedCategory();
        await CreateProduct(categoryId, "Savon", barcode: "123456");

        using var ctx = Database.CreateContext();
        var conflict = await Assert.ThrowsAsync<ConflictException>(() => new CreateProductCommandHandler(ctx, Numbers(ctx))
            .Handle(ProductCommand(categoryId, "Lessive", barcode: "123456"), CancellationToken.None));

        Assert.Equal("A Product with this Barcode already exists.", conflict.Message);
    }

    [Fact]
    public async Task CreateProduct_FailedSave_UsesUpItsCodeButTheNextOneIsUnique()
    {
        var categoryId = await SeedCategory();
        await CreateProduct(categoryId, "Savon");

        using (var ctx = Database.CreateContext())
        {
            await Assert.ThrowsAsync<ConflictException>(() => new CreateProductCommandHandler(ctx, Numbers(ctx))
                .Handle(ProductCommand(categoryId, "Savon"), CancellationToken.None));
        }

        await CreateProduct(categoryId, "Lessive");

        using var verify = Database.CreateContext();
        var codes = await verify.Products.OrderBy(p => p.Code).Select(p => p.Code).ToListAsync();
        Assert.Equal(["PRD-0001", "PRD-0003"], codes);
    }

    [Fact]
    public async Task CreateProduct_CategoryDeletedMeanwhile_IsConflict()
    {
        using var ctx = Database.CreateContext();
        var conflict = await Assert.ThrowsAsync<ConflictException>(() => new CreateProductCommandHandler(ctx, Numbers(ctx))
            .Handle(ProductCommand(Guid.NewGuid(), "Savon"), CancellationToken.None));

        Assert.Equal("The Category referenced by this Product no longer exists.", conflict.Message);
        using var verify = Database.CreateContext();
        Assert.False(await verify.Products.AnyAsync());
    }

    [Fact]
    public async Task DeleteCategory_ProductAddedAfterTheCheck_IsConflictAndKeepsTheCategory()
    {
        var categoryId = await SeedCategory();
        var addProductMeanwhile = new BeforeSaveInterceptor(async () =>
        {
            using var other = Database.CreateContext();
            other.Products.Add(Product.Create("PRD-0099", "Savon", categoryId, ProductType.Grocery,
                UnitOfMeasure.Piece, new Money(1000), null, 0));
            await other.SaveChangesAsync();
        });

        using var ctx = Database.CreateContext(addProductMeanwhile);
        var conflict = await Assert.ThrowsAsync<ConflictException>(() =>
            new DeleteCategoryCommandHandler(ctx).Handle(new DeleteCategoryCommand(categoryId), CancellationToken.None));

        Assert.Equal("This Category is still used by Product and cannot be deleted.", conflict.Message);
        using var verify = Database.CreateContext();
        Assert.True(await verify.Categories.AnyAsync(c => c.Id == categoryId));
    }
}
