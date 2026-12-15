using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Settings.Services;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Infrastructure.Data;


namespace SmartBar.Application.IntegrationTests.Infrastructure;

/// <summary>
/// Base class for integration tests. Creates a fresh in-memory SQLite database
/// per test to ensure full isolation between tests.
/// </summary>
public abstract class IntegrationTestBase : IDisposable
{
    protected readonly TestDatabase Database;
    protected readonly ApplicationDbContext Context;
    protected readonly IUser User;

    protected IntegrationTestBase()
    {
        Database = TestDatabase.CreateFresh();
        Context = Database.CreateContext();

        User = Substitute.For<IUser>();
        User.Id.Returns(Guid.NewGuid().ToString());
    }

    /// <summary>Noon in Madagascar (09:00 UTC): day prices apply.</summary>
    protected static readonly DateTimeOffset DayTimeUtc = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    /// <summary>23:00 in Madagascar (20:00 UTC): night prices apply.</summary>
    protected static readonly DateTimeOffset NightTimeUtc = new(2026, 12, 15, 20, 0, 0, TimeSpan.Zero);

    protected static INightPricing NightPricingAt(ApplicationDbContext ctx, DateTimeOffset utcNow)
        => new NightPricing(ctx, new FixedTimeProvider(utcNow), NullLogger<NightPricing>.Instance);

    protected static INightPricing DayPricing(ApplicationDbContext ctx) => NightPricingAt(ctx, DayTimeUtc);

    protected async Task<Guid> SeedCategory(string name = "Boissons")
    {
        using var ctx = Database.CreateContext();
        var category = Category.Create(name);
        ctx.Categories.Add(category);
        await ctx.SaveChangesAsync();
        return category.Id;
    }

    public void Dispose()
    {
        Context.Dispose();
        Database.Dispose();
    }
}
