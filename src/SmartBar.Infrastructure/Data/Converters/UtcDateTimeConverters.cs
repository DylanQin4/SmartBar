using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace SmartBar.Infrastructure.Data.Converters;

/// <summary>
/// PostgreSQL (Npgsql) only accepts DateTime with Kind=Utc for timestamptz columns.
/// Normalizes every DateTime to UTC on write and marks it as UTC on read.
/// Unspecified values (e.g. from JSON without offset) are treated as UTC.
/// </summary>
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => ToUtc(v),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
{
    internal static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}

public class NullableUtcDateTimeConverter() : ValueConverter<DateTime?, DateTime?>(
    v => v.HasValue ? UtcDateTimeConverter.ToUtc(v.Value) : v,
    v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
