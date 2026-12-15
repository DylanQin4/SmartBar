using Microsoft.EntityFrameworkCore;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Features.Purchasing.Constants;
using SmartBar.Domain.Features.Settings.Entities;

namespace SmartBar.Application.IntegrationTests.Features.ReferenceData;

/// <summary>Reference data is seeded by the model (HasData), not by the development-only initialiser.</summary>
[Collection(PostgresCollection.Name)]
public class ReferenceDataTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task WalkInSupplier_IsSeeded()
    {
        var supplier = await Context.Suppliers.SingleAsync(s => s.Id == SupplierDefaults.WalkInId);

        Assert.Equal(SupplierDefaults.WalkInName, supplier.Name);
        Assert.True(supplier.IsActive);
    }

    [Fact]
    public async Task AppSettings_IsSeededWithDefaults()
    {
        var settings = await Context.AppSettings.SingleAsync();
        var defaults = AppSettings.CreateDefault();

        Assert.Equal(AppSettings.SingletonId, settings.Id);
        Assert.Equal(defaults.NightStartTime, settings.NightStartTime);
        Assert.Equal(defaults.NightEndTime, settings.NightEndTime);
        Assert.Equal(defaults.TimeZoneId, settings.TimeZoneId);
    }
}
