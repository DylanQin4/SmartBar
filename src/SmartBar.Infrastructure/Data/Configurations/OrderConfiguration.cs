using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBar.Domain.Features.Sales.Entities;

namespace SmartBar.Infrastructure.Data.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.Property(o => o.Number)
            .IsRequired()
            .HasMaxLength(20);

        builder.HasIndex(o => o.Number)
            .IsUnique();

        builder.Property(o => o.Label)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(o => o.CustomerId);

        builder.OwnsOne(o => o.TotalGross, money =>
        {
            money.Property(m => m.Amount).HasColumnName("TotalGross").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("TotalGrossCurrency").HasMaxLength(10);
        });

        builder.OwnsOne(o => o.TotalDiscount, money =>
        {
            money.Property(m => m.Amount).HasColumnName("TotalDiscount").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("TotalDiscountCurrency").HasMaxLength(10);
        });

        builder.OwnsOne(o => o.TotalNet, money =>
        {
            money.Property(m => m.Amount).HasColumnName("TotalNet").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("TotalNetCurrency").HasMaxLength(10);
        });

        builder.OwnsOne(o => o.PaidAmount, money =>
        {
            money.Property(m => m.Amount).HasColumnName("PaidAmount").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("PaidAmountCurrency").HasMaxLength(10);
        });

        builder.Navigation(o => o.TotalGross).IsRequired();
        builder.Navigation(o => o.TotalDiscount).IsRequired();
        builder.Navigation(o => o.TotalNet).IsRequired();
        builder.Navigation(o => o.PaidAmount).IsRequired();

        builder.HasMany(o => o.Lines)
            .WithOne()
            .HasForeignKey("OrderId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(o => o.Payments)
            .WithOne()
            .HasForeignKey(p => p.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(o => o.Payments).UsePropertyAccessMode(PropertyAccessMode.Field);

        // Maps to the xmin system column: overlapping payments or a payment during closing cannot both succeed.
        builder.Property(o => o.Version).IsRowVersion();
    }
}

public class OrderPaymentConfiguration : IEntityTypeConfiguration<OrderPayment>
{
    public void Configure(EntityTypeBuilder<OrderPayment> builder)
    {
        builder.Property(p => p.Amount).HasPrecision(18, 2);
        builder.HasIndex(p => p.CashSessionId);
        builder.HasIndex(p => p.PaidAt);
    }
}
