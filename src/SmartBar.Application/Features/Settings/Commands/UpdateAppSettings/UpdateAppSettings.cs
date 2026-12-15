using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Settings.Services;
using SmartBar.Domain.Features.Settings.Entities;

namespace SmartBar.Application.Features.Settings.Commands.UpdateAppSettings;

public record UpdateAppSettingsCommand : IRequest
{
    public TimeOnly NightStartTime { get; init; }
    public TimeOnly NightEndTime { get; init; }
    public string TimeZoneId { get; init; } = AppSettings.DefaultTimeZoneId;
}

public class UpdateAppSettingsCommandValidator : AbstractValidator<UpdateAppSettingsCommand>
{
    public UpdateAppSettingsCommandValidator()
    {
        RuleFor(x => x.NightEndTime)
            .NotEqual(x => x.NightStartTime)
            .WithMessage("Night start and end times must differ.");

        RuleFor(x => x.TimeZoneId)
            .NotEmpty()
            .MaximumLength(AppSettings.TimeZoneIdMaxLength)
            .Must(ShopTime.IsValidTimeZone)
            .WithMessage("Unknown time zone.");
    }
}

public class UpdateAppSettingsCommandHandler(IApplicationDbContext context)
    : IRequestHandler<UpdateAppSettingsCommand>
{
    public async Task Handle(UpdateAppSettingsCommand request, CancellationToken cancellationToken)
    {
        var settings = await context.AppSettings
            .SingleOrDefaultAsync(s => s.Id == AppSettings.SingletonId, cancellationToken);

        if (settings is null)
        {
            settings = AppSettings.CreateDefault();
            context.AppSettings.Add(settings);
        }

        settings.Update(request.NightStartTime, request.NightEndTime, request.TimeZoneId);

        await context.SaveChangesAsync(cancellationToken);
    }
}
