using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;
using SmartBar.Domain.Exceptions;

namespace SmartBar.Infrastructure.Data;

/// <summary>
/// Turns the constraint violations a check-then-write race can still hit (unique index, foreign key)
/// into a 409 instead of a 500. The failed save has already been rolled back.
/// </summary>
public static class DatabaseErrors
{
    public static ConflictException? Translate(DbUpdateException exception, IModel model)
    {
        if (exception is DbUpdateConcurrencyException || exception.InnerException is not PostgresException error)
            return null;

        return error.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => new ConflictException(UniqueMessage(error, model), exception),
            PostgresErrorCodes.ForeignKeyViolation => new ConflictException(ForeignKeyMessage(error, model, exception), exception),
            _ => null
        };
    }

    private static string UniqueMessage(PostgresException error, IModel model)
    {
        var index = model.GetEntityTypes()
            .SelectMany(e => e.GetIndexes())
            .FirstOrDefault(i => i.GetDatabaseName() == error.ConstraintName);

        if (index is null)
            return "This record already exists.";

        var fields = string.Join(", ", index.Properties.Select(p => p.Name));
        return $"A {index.DeclaringEntityType.ClrType.Name} with this {fields} already exists.";
    }

    private static string ForeignKeyMessage(PostgresException error, IModel model, DbUpdateException exception)
    {
        var foreignKey = model.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys())
            .FirstOrDefault(f => f.GetConstraintName() == error.ConstraintName);

        var deleting = exception.Entries.Any(e => e.State == EntityState.Deleted);

        if (foreignKey is null)
            return deleting
                ? "This record is still used by other records and cannot be deleted."
                : "A referenced record no longer exists.";

        var principal = foreignKey.PrincipalEntityType.ClrType.Name;
        var dependent = foreignKey.DeclaringEntityType.ClrType.Name;

        return deleting
            ? $"This {principal} is still used by {dependent} and cannot be deleted."
            : $"The {principal} referenced by this {dependent} no longer exists.";
    }
}
