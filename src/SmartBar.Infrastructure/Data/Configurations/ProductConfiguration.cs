using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBar.Domain.Features.Catalog.Entities;

namespace SmartBar.Infrastructure.Data.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.Property(p => p.Code)
            .IsRequired()
            .HasMaxLength(Product.CodeMaxLength);
        builder.HasIndex(p => p.Code).IsUnique();

        builder.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(Product.NameMaxLength);
        builder.HasIndex(p => p.Name).IsUnique();

        builder.Property(p => p.Barcode)
            .HasMaxLength(Product.BarcodeMaxLength);
        builder.HasIndex(p => p.Barcode).IsUnique();

        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.Type);

        builder.Ignore(p => p.IsStockable);

        builder.OwnsOne(p => p.SellingPrice, money =>
        {
            money.Property(m => m.Amount).HasColumnName("SellingPrice").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("SellingPriceCurrency").HasMaxLength(10);
        });
        builder.Navigation(p => p.SellingPrice).IsRequired();

        builder.OwnsOne(p => p.NightPrice, money =>
        {
            money.Property(m => m.Amount).HasColumnName("NightPrice").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("NightPriceCurrency").HasMaxLength(10);
        });

        builder.OwnsOne(p => p.PourBottlePrice, money =>
        {
            money.Property(m => m.Amount).HasColumnName("PourBottlePrice").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("PourBottlePriceCurrency").HasMaxLength(10);
        });

        builder.OwnsMany(p => p.Units, unit =>
        {
            unit.ToTable("ProductUnits");
            unit.WithOwner().HasForeignKey("ProductId");
            unit.HasKey("ProductId", nameof(ProductUnit.Unit));
            unit.Ignore(u => u.IsSellable);
            unit.Property(u => u.QuantityInBaseUnit).HasPrecision(18, 4);
            unit.Property(u => u.SellingPrice).HasPrecision(18, 2);
            unit.Property(u => u.NightPrice).HasPrecision(18, 2);
        });

        builder.Navigation(p => p.Units)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
