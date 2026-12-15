using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Catalog.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Migrations;

/// <summary>CatalogV2 must upgrade a database that already contains products.</summary>
[Collection(PostgresCollection.Name)]
public class CatalogV2MigrationTests(PostgresFixture fixture)
{
    private const string InitialCreate = "20261215112059_InitialCreate";

    [Fact]
    public async Task Upgrade_DatabaseWithLegacyProducts_KeepsAndConvertsData()
    {
        var name = await fixture.CreateEmptyDatabaseAsync();
        try
        {
            await using var ctx = PostgresFixture.CreateContext(fixture.ConnectionStringFor(name));
            await ctx.GetService<IMigrator>().MigrateAsync(InitialCreate);

            await ctx.Database.ExecuteSqlRawAsync("""
                INSERT INTO "Products" ("Id","Name","Category","IsSellable","IsIngredient","SellingPrice","SellingPriceCurrency","BaseUnit","LowStockThreshold","IsActive","Created","LastModified") VALUES
                ('11111111-0000-0000-0000-000000000001','Marlboro',2,true,false,200,'MGA',0,0,true,'2026-01-01','2026-01-01'),
                ('11111111-0000-0000-0000-000000000002','Riz',7,true,false,3000,'MGA',0,0,true,'2026-01-02','2026-01-02'),
                ('11111111-0000-0000-0000-000000000003','Riz',4,true,false,5000,'MGA',0,0,true,'2026-01-03','2026-01-03');
                INSERT INTO "ProductUnitConversions" VALUES (gen_random_uuid(),1,0,20,'11111111-0000-0000-0000-000000000001');
                """);

            await ctx.Database.MigrateAsync();

            var products = await ctx.Products.Include(p => p.Units).OrderBy(p => p.Code).ToListAsync();
            Assert.Equal(["PRD-0001", "PRD-0002", "PRD-0003"], products.Select(p => p.Code));
            Assert.Equal(["Marlboro", "Riz", "Riz (2)"], products.Select(p => p.Name));
            Assert.Equal([ProductType.Cigarette, ProductType.Grocery, ProductType.Snack], products.Select(p => p.Type));

            var category = await ctx.Categories.SingleAsync();
            Assert.Equal("Uncategorized", category.Name);
            Assert.All(products, p => Assert.Equal(category.Id, p.CategoryId));

            var pack = Assert.Single(products[0].Units);
            Assert.Equal(UnitOfMeasure.Pack, pack.Unit);
            Assert.Equal(20, pack.QuantityInBaseUnit);
            Assert.False(pack.IsSellable);
        }
        finally
        {
            await fixture.DropDatabaseAsync(name);
        }
    }
}
