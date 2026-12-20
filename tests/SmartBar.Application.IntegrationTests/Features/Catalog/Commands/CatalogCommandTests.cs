using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Features.Catalog.Categories.Commands.DeleteCategory;
using SmartBar.Application.Features.Catalog.Categories.Commands.UpdateCategory;
using SmartBar.Application.Features.Catalog.Categories.Queries.GetCategories;
using SmartBar.Application.Features.Catalog.Categories.Queries.GetCategoryById;
using SmartBar.Application.Features.Catalog.Products.Commands.CreateProduct;
using SmartBar.Application.Features.Catalog.Products.Commands.DeactivateProduct;
using SmartBar.Application.Features.Catalog.Products.Commands.SetProductUnits;
using SmartBar.Application.Features.Catalog.Products.Queries.GetProductById;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Catalog.Enums;
using NotFoundException = Ardalis.GuardClauses.NotFoundException;

namespace SmartBar.Application.IntegrationTests.Features.Catalog.Commands;

[Collection(PostgresCollection.Name)]
public class CatalogCommandTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<Guid> CreateProduct(Guid categoryId, string name, string? barcode = null)
    {
        using var ctx = Database.CreateContext();
        return await new CreateProductCommandHandler(ctx, Numbers(ctx)).Handle(new CreateProductCommand
        {
            Name = name,
            Barcode = barcode,
            CategoryId = categoryId,
            Type = ProductType.Grocery,
            BaseUnit = UnitOfMeasure.Piece,
            SellingPrice = 1000
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UpdateCategory_ChangesNameAndDescription()
    {
        var categoryId = await SeedCategory("Bières");

        using (var ctx = Database.CreateContext())
            await new UpdateCategoryCommandHandler(ctx).Handle(
                new UpdateCategoryCommand { Id = categoryId, Name = " Boissons ", Description = "Fraîches" }, CancellationToken.None);

        using var verify = Database.CreateContext();
        var category = await new GetCategoryByIdQueryHandler(verify).Handle(new GetCategoryByIdQuery(categoryId), CancellationToken.None);
        Assert.Equal("Boissons", category.Name);
        Assert.Equal("Fraîches", category.Description);
    }

    [Fact]
    public async Task DeleteCategory_Unused_RemovesIt()
    {
        var categoryId = await SeedCategory("Bières");

        using (var ctx = Database.CreateContext())
            await new DeleteCategoryCommandHandler(ctx).Handle(new DeleteCategoryCommand(categoryId), CancellationToken.None);

        using var verify = Database.CreateContext();
        Assert.Empty(await new GetCategoriesQueryHandler(verify).Handle(new GetCategoriesQuery(), CancellationToken.None));
    }

    [Fact]
    public async Task DeactivateProduct_MarksItInactive()
    {
        var productId = await CreateProduct(await SeedCategory(), "Savon");

        using (var ctx = Database.CreateContext())
            await new DeactivateProductCommandHandler(ctx).Handle(new DeactivateProductCommand(productId), CancellationToken.None);

        using var verify = Database.CreateContext();
        Assert.False((await new GetProductByIdQueryHandler(verify).Handle(new GetProductByIdQuery(productId), CancellationToken.None)).IsActive);
    }

    [Fact]
    public async Task ProductsWithoutBarcode_CanBeSeveral()
    {
        var categoryId = await SeedCategory();

        await CreateProduct(categoryId, "Savon", barcode: "");
        await CreateProduct(categoryId, "Lessive", barcode: "  ");
        await CreateProduct(categoryId, "Bougie");

        using var verify = Database.CreateContext();
        Assert.Equal(3, await verify.Products.CountAsync(p => p.Barcode == null));
    }

    [Fact]
    public async Task UnknownIds_AreNotFound()
    {
        var id = Guid.NewGuid();
        using var ctx = Database.CreateContext();

        await Assert.ThrowsAsync<NotFoundException>(() => new UpdateCategoryCommandHandler(ctx)
            .Handle(new UpdateCategoryCommand { Id = id, Name = "X" }, CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() => new DeleteCategoryCommandHandler(ctx)
            .Handle(new DeleteCategoryCommand(id), CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() => new DeactivateProductCommandHandler(ctx)
            .Handle(new DeactivateProductCommand(id), CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() => new SetProductUnitsCommandHandler(ctx)
            .Handle(new SetProductUnitsCommand { ProductId = id }, CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() => new GetCategoryByIdQueryHandler(ctx)
            .Handle(new GetCategoryByIdQuery(id), CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() => new GetProductByIdQueryHandler(ctx)
            .Handle(new GetProductByIdQuery(id), CancellationToken.None));
    }
}
