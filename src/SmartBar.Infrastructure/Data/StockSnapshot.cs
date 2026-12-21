using Microsoft.EntityFrameworkCore;
using SmartBar.Domain.Features.Stock.Entities;
using SmartBar.Domain.Features.Stock.Enums;

namespace SmartBar.Infrastructure.Data;

/// <summary>
/// Keeps <c>StockItems</c> (the stock snapshot) in step with the stock movements being saved.
/// The change is applied as an atomic SQL upsert (quantity = quantity + delta) in the same transaction
/// as the movements: two sales saved at the same time can neither lose an update nor both insert the item.
/// </summary>
internal static class StockSnapshot
{
    public record Delta(Guid ProductId, decimal Quantity, DateTime At);

    /// <summary>Net change per product for the movements about to be inserted, in a fixed (product id) order
    /// so that concurrent saves lock rows in the same order and cannot deadlock.</summary>
    public static List<Delta> PendingDeltas(DbContext context)
        => context.ChangeTracker.Entries<StockMovement>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity)
            .GroupBy(m => m.ProductId)
            .Select(g => new Delta(
                g.Key,
                g.Sum(m => m.Direction == StockDirection.In ? m.Quantity : -m.Quantity),
                g.Max(m => m.Date)))
            .OrderBy(d => d.ProductId)
            .ToList();

    public static async Task ApplyAsync(DbContext context, IEnumerable<Delta> deltas, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var delta in deltas)
        {
            await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "StockItems" ("Id", "ProductId", "QuantityOnHand", "LastUpdated", "Created", "LastModified")
                VALUES ({Guid.NewGuid()}, {delta.ProductId}, {delta.Quantity}, {delta.At}, {now}, {now})
                ON CONFLICT ("ProductId") DO UPDATE SET
                    "QuantityOnHand" = "StockItems"."QuantityOnHand" + EXCLUDED."QuantityOnHand",
                    "LastUpdated" = EXCLUDED."LastUpdated",
                    "LastModified" = EXCLUDED."LastModified"
                """, cancellationToken);
        }
    }
}
