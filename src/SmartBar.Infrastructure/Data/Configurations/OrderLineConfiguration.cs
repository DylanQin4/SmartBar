using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBar.Domain.Features.Sales.Entities;

namespace SmartBar.Infrastructure.Data.Configurations;

public class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.Property(l => l.ProductName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(l => l.Quantity)
            .HasPrecision(18, 4);

        builder.Property(l => l.StockEquivalentQty)
            .HasPrecision(18, 4);

        builder.Property(l => l.ConsumedAmountAr)
            .HasPrecision(18, 2);

        builder.Property(l => l.ConsumedVolumeMl)
            .HasPrecision(18, 2);

        builder.OwnsOne(l => l.UnitPrice, money =>
        {
            money.Property(m => m.Amount).HasColumnName("UnitPrice").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("UnitPriceCurrency").HasMaxLength(10);
        });

        builder.OwnsOne(l => l.LineTotal, money =>
        {
            money.Property(m => m.Amount).HasColumnName("LineTotal").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("LineTotalCurrency").HasMaxLength(10);
        });

        builder.Navigation(l => l.UnitPrice).IsRequired();
        builder.Navigation(l => l.LineTotal).IsRequired();
    }
}
