using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Features.Settings.Commands.UpdateAppSettings;
using SmartBar.Application.Features.Settings.Queries.GetAppSettings;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Settings.Entities;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.IntegrationTests.Features.Settings;

[Collection(PostgresCollection.Name)]
public class SettingsTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static UpdateAppSettingsCommand Window(int start, int end, string timeZoneId = AppSettings.DefaultTimeZoneId) => new()
    {
        NightStartTime = new TimeOnly(start, 0), NightEndTime = new TimeOnly(end, 0), TimeZoneId = timeZoneId
    };

    private async Task Update(UpdateAppSettingsCommand command)
    {
        using var ctx = Database.CreateContext();
        await new UpdateAppSettingsCommandHandler(ctx).Handle(command, CancellationToken.None);
    }

    private async Task<AppSettings> Saved()
    {
        using var ctx = Database.CreateContext();
        return await ctx.AppSettings.SingleAsync();
    }

    [Fact]
    public async Task Update_SavesTheWindowOnTheSeededRow()
    {
        await Update(Window(21, 5, " UTC "));

        var settings = await Saved();
        Assert.Equal(AppSettings.SingletonId, settings.Id);
        Assert.Equal(new TimeOnly(21, 0), settings.NightStartTime);
        Assert.Equal(new TimeOnly(5, 0), settings.NightEndTime);
        Assert.Equal("UTC", settings.TimeZoneId);
    }

    [Fact]
    public async Task Update_MissingRow_IsRecreated()
    {
        using (var ctx = Database.CreateContext())
        {
            ctx.AppSettings.RemoveRange(ctx.AppSettings);
            await ctx.SaveChangesAsync();
        }

        await Update(Window(23, 4));

        Assert.Equal(new TimeOnly(23, 0), (await Saved()).NightStartTime);
    }

    [Fact]
    public async Task Update_MissingRowCreatedMeanwhile_IsConflictAndKeepsOneRow()
    {
        using (var ctx = Database.CreateContext())
        {
            ctx.AppSettings.RemoveRange(ctx.AppSettings);
            await ctx.SaveChangesAsync();
        }

        using (var ctx = Database.CreateContext(new BeforeSaveInterceptor(() => Update(Window(20, 2)))))
            await Assert.ThrowsAsync<ConflictException>(() =>
                new UpdateAppSettingsCommandHandler(ctx).Handle(Window(23, 4), CancellationToken.None));

        Assert.Equal(new TimeOnly(20, 0), (await Saved()).NightStartTime);
    }

    [Fact]
    public async Task Update_InvalidWindow_IsRefusedAndKeepsTheSavedOne()
    {
        await Assert.ThrowsAsync<BuisnessRuleException>(() => Update(Window(22, 22)));

        var settings = await Saved();
        Assert.Equal(AppSettings.DefaultNightStartTime, settings.NightStartTime);
        Assert.Equal(AppSettings.DefaultNightEndTime, settings.NightEndTime);
    }

    [Fact]
    public async Task Get_MissingRow_ReturnsTheDefaults()
    {
        using var ctx = Database.CreateContext();
        ctx.AppSettings.RemoveRange(ctx.AppSettings);
        await ctx.SaveChangesAsync();

        var dto = await new GetAppSettingsQueryHandler(ctx).Handle(new GetAppSettingsQuery(), CancellationToken.None);

        Assert.Equal(AppSettings.DefaultNightStartTime, dto.NightStartTime);
        Assert.Equal(AppSettings.DefaultTimeZoneId, dto.TimeZoneId);
    }

    [Fact]
    public async Task Api_AdministratorsWrite_EveryoneSignedInReads_ErrorsAre400()
    {
        await using var api = new ApiFactory(Database);
        await api.CreateUserAsync("owner", UserRoles.Administrator);
        await api.CreateUserAsync("rabe", UserRoles.Cashier);
        var admin = await api.LoggedInAsync("owner");
        var cashier = await api.LoggedInAsync("rabe");

        var updated = await admin.PutAsJsonAsync("/api/settings",
            new { nightStartTime = "21:00:00", nightEndTime = "05:00:00", timeZoneId = AppSettings.DefaultTimeZoneId });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        var read = await cashier.GetFromJsonAsync<AppSettingsDto>("/api/settings");
        Assert.Equal(new TimeOnly(21, 0), read!.NightStartTime);

        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PutAsJsonAsync("/api/settings",
            new { nightStartTime = "20:00:00", nightEndTime = "05:00:00", timeZoneId = AppSettings.DefaultTimeZoneId })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/settings",
            new { nightStartTime = "22:00:00", nightEndTime = "22:00:00", timeZoneId = AppSettings.DefaultTimeZoneId })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/settings",
            new { nightStartTime = "22:00:00", nightEndTime = "06:00:00", timeZoneId = "Mars/Olympus" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewDevice().GetAsync("/api/settings")).StatusCode);
        Assert.Equal(new TimeOnly(21, 0), (await Saved()).NightStartTime);
    }
}
