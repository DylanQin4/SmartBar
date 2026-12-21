using Microsoft.EntityFrameworkCore.Diagnostics;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Infrastructure.Data;

namespace SmartBar.Application.IntegrationTests.Infrastructure;

/// <summary>A PostgreSQL database dedicated to one test (copy of the migrated template).</summary>
public sealed class TestDatabase(PostgresFixture fixture, string name) : IAsyncDisposable
{
    private readonly string _connectionString = fixture.ConnectionStringFor(name);

    public string ConnectionString => _connectionString;

    public ApplicationDbContext CreateContext(params IInterceptor[] interceptors)
        => PostgresFixture.CreateContext(_connectionString, interceptors);

    public IApplicationDbContext CreateDbContext() => CreateContext();

    public static async Task<TestDatabase> CreateAsync(PostgresFixture fixture)
        => new(fixture, await fixture.CreateDatabaseAsync());

    public ValueTask DisposeAsync() => new(fixture.DropDatabaseAsync(name));
}
