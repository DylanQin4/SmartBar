using SmartBar.Domain.Features.Users.Enums;
using Microsoft.EntityFrameworkCore.Diagnostics;
﻿using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Common.Security;
using SmartBar.Application.Features.CashRegister.Services;
using SmartBar.Application.Features.Settings.Services;
using SmartBar.Application.Features.Stock.Services;
using SmartBar.Domain.Features.Catalog.Entities;
using SmartBar.Infrastructure.Data;
using SmartBar.Infrastructure.Data.Sequences;

namespace SmartBar.Application.IntegrationTests.Infrastructure;

/// <summary>
/// Base class for integration tests. Each test runs against its own PostgreSQL database
/// (same engine and migrations as production). Derived classes must carry
/// <c>[Collection(PostgresCollection.Name)]</c>.
/// </summary>
public abstract class IntegrationTestBase(PostgresFixture fixture) : IAsyncLifetime
{
    protected TestDatabase Database = null!;
    protected ApplicationDbContext Context = null!;
    protected readonly IUser User = CreateUser();

    public async Task InitializeAsync()
    {
        Database = await TestDatabase.CreateAsync(fixture);
        Context = Database.CreateContext();
    }

    public async Task DisposeAsync()
    {
        await Context.DisposeAsync();
        await Database.DisposeAsync();
    }

    /// <summary>A signed-in cashier, for handlers that check the till roles.</summary>
    protected static readonly IUser Cashier = CreateUser(nameof(UserRoles.Cashier));

    private static IUser CreateUser(params string[] roles)
    {
        var user = Substitute.For<IUser>();
        user.Id.Returns(Guid.NewGuid().ToString());
        user.Roles.Returns([.. roles]);
        return user;
    }

    /// <summary>Noon in Madagascar (09:00 UTC): day prices apply.</summary>
    protected static readonly DateTimeOffset DayTimeUtc = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    /// <summary>23:00 in Madagascar (20:00 UTC): night prices apply.</summary>
    protected static readonly DateTimeOffset NightTimeUtc = new(2026, 12, 15, 20, 0, 0, TimeSpan.Zero);

    protected static INightPricing NightPricingAt(ApplicationDbContext ctx, DateTimeOffset utcNow)
        => new NightPricing(ctx, new FixedTimeProvider(utcNow), NullLogger<NightPricing>.Instance);

    protected static INightPricing DayPricing(ApplicationDbContext ctx) => NightPricingAt(ctx, DayTimeUtc);

    protected static INumberSequence Numbers(ApplicationDbContext ctx) => new DatabaseNumberSequence(ctx);

    protected static ICashRegister CashRegisterFor(ApplicationDbContext ctx)
        => new CashRegisterService(ctx, new FixedTimeProvider(DayTimeUtc));

    protected static IApprovalService Approved()
    {
        var approval = Substitute.For<IApprovalService>();
        approval.ApproveAsync(Arg.Any<ApprovalCredentials?>(), Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());
        return approval;
    }

    protected IdentityTestScope IdentityScope(params IInterceptor[] interceptors) => new(Database, interceptors);

    protected static IStockService StockFor(ApplicationDbContext ctx) => new StockService(ctx);

    protected async Task<Guid> SeedCategory(string name = "Boissons")
    {
        using var ctx = Database.CreateContext();
        var category = Category.Create(name);
        ctx.Categories.Add(category);
        await ctx.SaveChangesAsync();
        return category.Id;
    }
}
