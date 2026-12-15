namespace SmartBar.Infrastructure.Data.Seeds;

/// <summary>
/// Reference data inserted by migrations (HasData), so it exists in every environment.
/// Audit dates must be constant, otherwise EF generates a new migration each time.
/// </summary>
internal static class SeedData
{
    public static readonly DateTimeOffset Date = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static T WithSeedAudit<T>(this T entity) where T : Domain.Common.BaseAuditableEntity
    {
        entity.Created = Date;
        entity.LastModified = Date;
        return entity;
    }
}
