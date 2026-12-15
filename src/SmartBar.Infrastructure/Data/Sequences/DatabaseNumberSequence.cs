using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Infrastructure.Data.Sequences;

public static class SequenceNames
{
    public const string OrderNumbers = "OrderNumbers";
    public const string ProductCodes = "ProductCodes";

    public static string For(NumberSequence sequence) => sequence switch
    {
        NumberSequence.OrderNumber => OrderNumbers,
        NumberSequence.ProductCode => ProductCodes,
        _ => throw new ArgumentOutOfRangeException(nameof(sequence), sequence, null)
    };

    public static void Configure(ModelBuilder builder)
    {
        builder.HasSequence<long>(OrderNumbers);
        builder.HasSequence<long>(ProductCodes);
    }
}

/// <summary>PostgreSQL sequences: nextval() is atomic, so concurrent creations never get the same number.</summary>
public class DatabaseNumberSequence(ApplicationDbContext context) : INumberSequence
{
    public Task<long> NextAsync(NumberSequence sequence, CancellationToken cancellationToken)
    {
        // The name comes from a fixed whitelist (SequenceNames), never from user input.
        var sql = $"""SELECT nextval('"{SequenceNames.For(sequence)}"') AS "Value" """;

        return context.Database
            .SqlQueryRaw<long>(sql)
            .SingleAsync(cancellationToken);
    }
}
