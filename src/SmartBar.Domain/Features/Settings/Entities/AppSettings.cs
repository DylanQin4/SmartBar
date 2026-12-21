using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Common;

namespace SmartBar.Domain.Features.Settings.Entities;

/// <summary>Global application settings. Single row identified by <see cref="SingletonId"/>.</summary>
public class AppSettings : BaseAuditableEntity
{
    public static readonly Guid SingletonId = new("00000000-0000-0000-0000-000000000001");
    public static readonly TimeOnly DefaultNightStartTime = new(22, 0);
    public static readonly TimeOnly DefaultNightEndTime = new(6, 0);
    public const string DefaultTimeZoneId = "Indian/Antananarivo";
    public const int TimeZoneIdMaxLength = 64;

    /// <summary>Local time from which the night price applies.</summary>
    public TimeOnly NightStartTime { get; private set; }

    /// <summary>Local time at which the night price stops applying (may be after midnight).</summary>
    public TimeOnly NightEndTime { get; private set; }

    /// <summary>IANA time zone of the shop, used to convert UTC to local time.</summary>
    public string TimeZoneId { get; private set; } = DefaultTimeZoneId;

    private AppSettings() { }

    public static AppSettings CreateDefault() => new()
    {
        Id = SingletonId,
        NightStartTime = DefaultNightStartTime,
        NightEndTime = DefaultNightEndTime,
        TimeZoneId = DefaultTimeZoneId
    };

    public void Update(TimeOnly nightStartTime, TimeOnly nightEndTime, string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            throw new BuisnessRuleException("The time zone is required.");

        if (nightStartTime == nightEndTime)
            throw new BuisnessRuleException("Night start and end times must differ.");

        NightStartTime = nightStartTime;
        NightEndTime = nightEndTime;
        TimeZoneId = timeZoneId.Trim();
    }

    /// <summary>True when <paramref name="localTime"/> falls in the night window (which may wrap past midnight).</summary>
    public bool IsNight(TimeOnly localTime)
        => NightStartTime < NightEndTime
            ? localTime >= NightStartTime && localTime < NightEndTime
            : localTime >= NightStartTime || localTime < NightEndTime;
}
