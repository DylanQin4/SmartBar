using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Settings.Entities;

namespace SmartBar.Application.Features.Settings.Services;

public class NightPricing(IApplicationDbContext context, TimeProvider timeProvider) : INightPricing
{
    public async Task<bool> IsNightAsync(CancellationToken cancellationToken)
    {
        var settings = await context.AppSettings
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == AppSettings.SingletonId, cancellationToken)
            ?? AppSettings.CreateDefault();

        var localTime = ShopTime.ToLocal(timeProvider.GetUtcNow(), settings.TimeZoneId);
        return settings.IsNight(TimeOnly.FromDateTime(localTime));
    }
}

public static class ShopTime
{
    // Madagascar has no daylight saving time: a fixed UTC+3 offset is a safe fallback
    // when the host has no tz database (e.g. minimal container images).
    private static readonly TimeSpan FallbackOffset = TimeSpan.FromHours(3);

    public static DateTime ToLocal(DateTimeOffset utcNow, string timeZoneId)
    {
        return TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var timeZone)
            ? TimeZoneInfo.ConvertTime(utcNow, timeZone).DateTime
            : utcNow.ToOffset(FallbackOffset).DateTime;
    }

    public static bool IsValidTimeZone(string timeZoneId)
        => TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _);
}
