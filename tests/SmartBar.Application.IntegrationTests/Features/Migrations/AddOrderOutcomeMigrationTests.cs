using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Migrations;

/// <summary>AddOrderOutcome must give orders closed before it a Paid or Credit outcome.</summary>
[Collection(PostgresCollection.Name)]
public class AddOrderOutcomeMigrationTests(PostgresFixture fixture)
{
    private const string BeforeOutcome = "20261215234856_AddOrderPayments";

    [Fact]
    public async Task Upgrade_SetsOutcomeOfClosedOrdersOnly()
    {
        var name = await fixture.CreateEmptyDatabaseAsync();
        try
        {
            await using var ctx = PostgresFixture.CreateContext(fixture.ConnectionStringFor(name));
            await ctx.GetService<IMigrator>().MigrateAsync(BeforeOutcome);

            await ctx.Database.ExecuteSqlRawAsync("""
                INSERT INTO "Orders" ("Id","Number","Label","Status","TotalGross","TotalGrossCurrency","TotalDiscount","TotalDiscountCurrency","TotalNet","TotalNetCurrency","PaidAmount","PaidAmountCurrency","OpenedAt","Created","LastModified") VALUES
                ('22222222-0000-0000-0000-000000000001','CMD-00001','Table 1',1,6000,'MGA',0,'MGA',6000,'MGA',6000,'MGA','2026-01-01','2026-01-01','2026-01-01'),
                ('22222222-0000-0000-0000-000000000002','CMD-00002','Table 2',1,6000,'MGA',0,'MGA',6000,'MGA',1000,'MGA','2026-01-01','2026-01-01','2026-01-01'),
                ('22222222-0000-0000-0000-000000000003','CMD-00003','Table 3',0,6000,'MGA',0,'MGA',6000,'MGA',0,'MGA','2026-01-01','2026-01-01','2026-01-01');
                """);

            await ctx.Database.MigrateAsync();

            var outcomes = await ctx.Orders.OrderBy(o => o.Number).Select(o => o.Outcome).ToListAsync();
            Assert.Equal([OrderOutcome.Paid, OrderOutcome.Credit, null], outcomes);
        }
        finally
        {
            await fixture.DropDatabaseAsync(name);
        }
    }
}
