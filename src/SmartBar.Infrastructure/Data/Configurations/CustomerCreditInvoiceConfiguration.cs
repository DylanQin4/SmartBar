using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBar.Domain.Features.CustomerCredits.Entities;

namespace SmartBar.Infrastructure.Data.Configurations;

public class CustomerCreditInvoiceConfiguration : IEntityTypeConfiguration<CustomerCreditInvoice>
{
    public void Configure(EntityTypeBuilder<CustomerCreditInvoice> builder)
    {
        builder.Property(x => x.OrderNumber)
            .IsRequired()
            .HasMaxLength(20);

        builder.HasIndex(x => x.OrderId)
            .IsUnique();

        builder.OwnsOne(x => x.TotalAmount, money =>
        {
            money.Property(m => m.Amount).HasColumnName("TotalAmount").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("TotalAmountCurrency").HasMaxLength(10);
        });

        builder.OwnsOne(x => x.PaidAmount, money =>
        {
            money.Property(m => m.Amount).HasColumnName("PaidAmount").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("PaidAmountCurrency").HasMaxLength(10);
        });

        builder.OwnsOne(x => x.RemainingAmount, money =>
        {
            money.Property(m => m.Amount).HasColumnName("RemainingAmount").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("RemainingAmountCurrency").HasMaxLength(10);
        });

        builder.Navigation(x => x.TotalAmount).IsRequired();
        builder.Navigation(x => x.PaidAmount).IsRequired();
        builder.Navigation(x => x.RemainingAmount).IsRequired();
    }
}
