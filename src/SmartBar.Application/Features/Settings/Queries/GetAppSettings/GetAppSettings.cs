using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Settings.Entities;

namespace SmartBar.Application.Features.Settings.Queries.GetAppSettings;

public record AppSettingsDto(TimeOnly NightStartTime, TimeOnly NightEndTime, string TimeZoneId);

public record GetAppSettingsQuery : IRequest<AppSettingsDto>;

public class GetAppSettingsQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetAppSettingsQuery, AppSettingsDto>
{
    public async Task<AppSettingsDto> Handle(GetAppSettingsQuery request, CancellationToken cancellationToken)
    {
        var settings = await context.AppSettings
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == AppSettings.SingletonId, cancellationToken)
            ?? AppSettings.CreateDefault();

        return new AppSettingsDto(settings.NightStartTime, settings.NightEndTime, settings.TimeZoneId);
    }
}
