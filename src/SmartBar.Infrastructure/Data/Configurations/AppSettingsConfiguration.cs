using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBar.Domain.Features.Settings.Entities;
using SmartBar.Infrastructure.Data.Seeds;

namespace SmartBar.Infrastructure.Data.Configurations;

public class AppSettingsConfiguration : IEntityTypeConfiguration<AppSettings>
{
    public void Configure(EntityTypeBuilder<AppSettings> builder)
    {
        builder.Property(s => s.TimeZoneId)
            .IsRequired()
            .HasMaxLength(AppSettings.TimeZoneIdMaxLength);

        // Seeded through the migration so every environment (dev, VPS) has the row.
        builder.HasData(AppSettings.CreateDefault().WithSeedAudit());
    }
}
