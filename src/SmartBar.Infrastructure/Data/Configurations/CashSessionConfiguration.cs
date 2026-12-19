using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartBar.Domain.Features.CashRegister.Entities;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Infrastructure.Data.Configurations;

public class CashSessionConfiguration : IEntityTypeConfiguration<CashSession>
{
    public void Configure(EntityTypeBuilder<CashSession> builder)
    {
        builder.Property(s => s.OpeningFloat).HasPrecision(18, 2);
        builder.Property(s => s.ExpectedCash).HasPrecision(18, 2);
        builder.Property(s => s.CountedCash).HasPrecision(18, 2);
        builder.Property(s => s.Variance).HasPrecision(18, 2);
        builder.Property(s => s.OpenedBy).HasMaxLength(450);

        // Maps to the xmin system column: a stale session (closed or changed meanwhile) cannot be saved.
        builder.Property(s => s.Version).IsRowVersion();
        builder.Property(s => s.ClosedBy).HasMaxLength(450);
        builder.Property(s => s.ClosedApprovedBy).HasMaxLength(450);

        // At most one open session, enforced by the database even for concurrent requests.
        builder.HasIndex(s => s.Status)
            .IsUnique()
            .HasFilter($"\"Status\" = {(int)CashSessionStatus.Open}")
            .HasDatabaseName("IX_CashSessions_SingleOpen");

        builder.HasIndex(s => s.OpenedAt);

        builder.HasMany(s => s.Movements)
            .WithOne()
            .HasForeignKey(m => m.CashSessionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(s => s.Movements).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class CashMovementConfiguration : IEntityTypeConfiguration<CashMovement>
{
    public void Configure(EntityTypeBuilder<CashMovement> builder)
    {
        builder.Property(m => m.Amount).HasPrecision(18, 2);
        builder.Property(m => m.Notes).HasMaxLength(CashMovement.NotesMaxLength);
        builder.Ignore(m => m.SignedAmount);

        builder.HasIndex(m => m.Date);
        builder.HasIndex(m => m.ReferenceId);
    }
}
