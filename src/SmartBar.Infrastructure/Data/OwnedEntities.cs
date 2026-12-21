using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using SmartBar.Domain.Common;

namespace SmartBar.Infrastructure.Data;

/// <summary>
/// An owned entity (a product unit, a price) is part of its owner: when it is added, changed or removed,
/// the owner is saved as modified, so its audit fields are updated and its concurrency token is checked.
/// </summary>
public static class OwnedEntities
{
    public static void MarkOwnersModified(ChangeTracker changeTracker)
    {
        changeTracker.DetectChanges();

        var changedOwned = changeTracker.Entries()
            .Where(e => e.Metadata.IsOwned() && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        foreach (var owned in changedOwned)
        {
            var owner = RootOwner(changeTracker, owned);
            if (owner is not { State: EntityState.Unchanged })
                continue;

            if (owner.Entity is BaseAuditableEntity)
                owner.Property(nameof(BaseAuditableEntity.LastModified)).IsModified = true;
            else
                owner.State = EntityState.Modified;
        }
    }

    private static EntityEntry? RootOwner(ChangeTracker changeTracker, EntityEntry owned)
    {
        var entry = owned;
        while (entry.Metadata.IsOwned())
        {
            var ownership = entry.Metadata.FindOwnership()!;
            var key = ownership.Properties.Select(p => KeyValue(entry, p)).ToArray();

            entry = changeTracker.Entries().FirstOrDefault(e =>
                e.Metadata == ownership.PrincipalEntityType &&
                ownership.PrincipalKey.Properties.Select(p => KeyValue(e, p)).SequenceEqual(key));

            if (entry is null)
                return null;
        }

        return entry;
    }

    private static object? KeyValue(EntityEntry entry, IProperty property)
        => entry.State == EntityState.Deleted
            ? entry.Property(property.Name).OriginalValue
            : entry.Property(property.Name).CurrentValue;
}
