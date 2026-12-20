using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartBar.Application.IntegrationTests.Infrastructure;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Application.IntegrationTests.Features.Data;

public class DatabaseErrorsTests
{
    private static readonly Microsoft.EntityFrameworkCore.Metadata.IModel Model =
        PostgresFixture.CreateContext("Host=unused").Model;

    private static DbUpdateException Failure(string sqlState)
        => new("failed", new PostgresException("message", "ERROR", "ERROR", sqlState));

    [Fact]
    public void UniqueViolation_OnUnknownConstraint_IsGenericConflict()
    {
        var conflict = DatabaseErrors.Translate(Failure(PostgresErrorCodes.UniqueViolation), Model);

        Assert.Equal("This record already exists.", conflict?.Message);
    }

    [Fact]
    public void ForeignKeyViolation_OnUnknownConstraint_IsGenericConflict()
    {
        var conflict = DatabaseErrors.Translate(Failure(PostgresErrorCodes.ForeignKeyViolation), Model);

        Assert.Equal("A referenced record no longer exists.", conflict?.Message);
    }

    [Theory]
    [InlineData(PostgresErrorCodes.StringDataRightTruncation)]
    [InlineData(PostgresErrorCodes.NotNullViolation)]
    [InlineData(PostgresErrorCodes.CheckViolation)]
    [InlineData(PostgresErrorCodes.SerializationFailure)]
    public void OtherDatabaseErrors_AreNotTranslated(string sqlState)
        => Assert.Null(DatabaseErrors.Translate(Failure(sqlState), Model));

    [Fact]
    public void ConcurrencyConflict_IsNotTranslated()
        => Assert.Null(DatabaseErrors.Translate(new DbUpdateConcurrencyException("stale"), Model));

    [Fact]
    public void NonPostgresFailure_IsNotTranslated()
        => Assert.Null(DatabaseErrors.Translate(new DbUpdateException("failed", new TimeoutException()), Model));
}
