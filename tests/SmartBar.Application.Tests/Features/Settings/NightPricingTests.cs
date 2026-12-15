using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Settings.Services;
using SmartBar.Application.Tests.Common.Fixtures;
using SmartBar.Domain.Features.Settings.Entities;

namespace SmartBar.Application.Tests.Features.Settings;

public class NightPricingTests
{
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static IApplicationDbContext ContextWithoutSettingsRow()
    {
        var data = Enumerable.Empty<AppSettings>().AsQueryable();
        var dbSet = Substitute.For<DbSet<AppSettings>, IQueryable<AppSettings>, IAsyncEnumerable<AppSettings>>();
        ((IQueryable<AppSettings>)dbSet).Provider.Returns(new TestAsyncQueryProvider<AppSettings>(data.Provider));
        ((IQueryable<AppSettings>)dbSet).Expression.Returns(data.Expression);
        ((IQueryable<AppSettings>)dbSet).ElementType.Returns(data.ElementType);

        var context = Substitute.For<IApplicationDbContext>();
        context.AppSettings.Returns(dbSet);
        return context;
    }

    // Madagascar is UTC+3: default night window 22:00–06:00 local = 19:00–03:00 UTC.
    [Theory]
    [InlineData(18, 59, false)] // 21:59 local
    [InlineData(19, 30, true)]  // 22:30 local
    [InlineData(22, 30, true)]  // 01:30 local
    [InlineData(3, 0, false)]   // 06:00 local
    [InlineData(21, 0, true)]   // 00:00 local, while UTC is still 21:00
    public async Task IsNightAsync_ConvertsUtcToShopTime(int utcHour, int utcMinute, bool expected)
    {
        var now = new DateTimeOffset(2026, 12, 15, utcHour, utcMinute, 0, TimeSpan.Zero);
        var pricing = new NightPricing(ContextWithoutSettingsRow(), new FixedTimeProvider(now), NullLogger<NightPricing>.Instance);

        Assert.Equal(expected, await pricing.IsNightAsync(CancellationToken.None));
    }

    [Fact]
    public void ShopTime_UnknownTimeZone_FallsBackToUtcPlus3()
    {
        var now = new DateTimeOffset(2026, 12, 15, 19, 0, 0, TimeSpan.Zero);

        Assert.Equal(22, ShopTime.ToLocal(now, "Not/AZone").Hour);
    }

    [Theory]
    [InlineData("Indian/Antananarivo", true)] // default: always accepted (UTC+3 fallback without tz data)
    [InlineData("UTC", true)]
    [InlineData("Mars/Olympus_Mons", false)]
    public void IsValidTimeZone(string timeZoneId, bool expected)
        => Assert.Equal(expected, ShopTime.IsValidTimeZone(timeZoneId));
}
