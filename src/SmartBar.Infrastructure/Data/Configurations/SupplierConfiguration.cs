using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBar.Domain.Features.Purchasing.Entities;
using SmartBar.Infrastructure.Data.Seeds;

namespace SmartBar.Infrastructure.Data.Configurations;

public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.Property(s => s.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.HasIndex(s => s.Name).IsUnique();

        builder.Property(s => s.Phone)
            .HasMaxLength(50);

        builder.HasData(Supplier.CreateWalkIn().WithSeedAudit());
    }
}
