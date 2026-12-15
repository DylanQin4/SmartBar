using SmartBar.Domain.Features.Settings.Entities;

namespace SmartBar.Domain.Tests.Features.Settings;

public class AppSettingsTests
{
    [Theory]
    [InlineData("21:59", false)]
    [InlineData("22:00", true)]
    [InlineData("23:30", true)]
    [InlineData("01:30", true)]
    [InlineData("05:59", true)]
    [InlineData("06:00", false)]
    [InlineData("12:00", false)]
    public void IsNight_DefaultWindowWrapsPastMidnight(string time, bool expected)
    {
        var settings = AppSettings.CreateDefault();

        Assert.Equal(expected, settings.IsNight(TimeOnly.Parse(time)));
    }

    [Theory]
    [InlineData("17:59", false)]
    [InlineData("18:00", true)]
    [InlineData("20:00", false)]
    public void IsNight_SameDayWindow(string time, bool expected)
    {
        var settings = AppSettings.CreateDefault();
        settings.Update(new TimeOnly(18, 0), new TimeOnly(20, 0), AppSettings.DefaultTimeZoneId);

        Assert.Equal(expected, settings.IsNight(TimeOnly.Parse(time)));
    }

    [Fact]
    public void Update_SameStartAndEnd_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            AppSettings.CreateDefault().Update(new TimeOnly(22, 0), new TimeOnly(22, 0), "UTC"));
    }
}
