using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBar.Domain.Features.Settings.Entities;

namespace SmartBar.Infrastructure.Data.Configurations;

public class AppSettingsConfiguration : IEntityTypeConfiguration<AppSettings>
{
    public void Configure(EntityTypeBuilder<AppSettings> builder)
    {
        builder.Property(s => s.TimeZoneId)
            .IsRequired()
            .HasMaxLength(AppSettings.TimeZoneIdMaxLength);

        // Seeded through the migration so every environment (dev, VPS) has the row.
        builder.HasData(new
        {
            Id = AppSettings.SingletonId,
            NightStartTime = AppSettings.DefaultNightStartTime,
            NightEndTime = AppSettings.DefaultNightEndTime,
            TimeZoneId = AppSettings.DefaultTimeZoneId,
            Created = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            LastModified = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        });
    }
}
