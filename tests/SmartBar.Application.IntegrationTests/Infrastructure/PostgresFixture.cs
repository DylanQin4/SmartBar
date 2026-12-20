using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartBar.Infrastructure.Data;
using Testcontainers.PostgreSql;

namespace SmartBar.Application.IntegrationTests.Infrastructure;

/// <summary>
/// One PostgreSQL container for the whole test run. Migrations are applied once to a
/// template database; every test then gets its own copy (CREATE DATABASE ... TEMPLATE),
/// which is fast and fully isolated.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string TemplateDatabase = "smartbar_template";

    private PostgreSqlContainer _container = null!;

    public async Task InitializeAsync()
    {
        UseRootlessDockerIfNeeded();

        _container = new PostgreSqlBuilder("postgres:17").Build();
        await _container.StartAsync();

        await ExecuteOnServerAsync($"""CREATE DATABASE "{TemplateDatabase}" """);

        await using (var context = CreateContext(ConnectionStringFor(TemplateDatabase)))
        {
            await context.Database.MigrateAsync();
        }

        // A database used as a template must have no open connection.
        NpgsqlConnection.ClearAllPools();
    }

    public async Task<string> CreateDatabaseAsync()
    {
        var name = $"test_{Guid.NewGuid():N}";
        await ExecuteOnServerAsync($"""CREATE DATABASE "{name}" TEMPLATE "{TemplateDatabase}" """);
        return name;
    }

    /// <summary>An empty database (no migration applied), for migration tests.</summary>
    public async Task<string> CreateEmptyDatabaseAsync()
    {
        var name = $"test_{Guid.NewGuid():N}";
        await ExecuteOnServerAsync($"""CREATE DATABASE "{name}" """);
        return name;
    }

    public Task DropDatabaseAsync(string name)
        => ExecuteOnServerAsync($"""DROP DATABASE IF EXISTS "{name}" WITH (FORCE)""");

    public string ConnectionStringFor(string database)
        => new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = database }.ConnectionString;

    public static ApplicationDbContext CreateContext(string connectionString, params IInterceptor[] interceptors)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .AddInterceptors(interceptors)
            .Options);

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    private async Task ExecuteOnServerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionStringFor("postgres"));
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Rootless Docker listens on $XDG_RUNTIME_DIR/docker.sock instead of /var/run/docker.sock;
    /// when that socket exists it is preferred (a rootful daemon may also be installed but not
    /// accessible to the user). An explicit DOCKER_HOST always wins. Ryuk (Testcontainers' reaper) does not start under
    /// rootless Docker, so it is disabled there: DisposeAsync removes the container itself
    /// (only a crashed test run can leave one behind).
    /// </summary>
    private static void UseRootlessDockerIfNeeded()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOCKER_HOST")))
            return;

        var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        var socket = string.IsNullOrEmpty(runtimeDir) ? null : Path.Combine(runtimeDir, "docker.sock");

        if (socket is not null && File.Exists(socket))
        {
            Environment.SetEnvironmentVariable("DOCKER_HOST", $"unix://{socket}");
            Environment.SetEnvironmentVariable("TESTCONTAINERS_RYUK_DISABLED", "true");
        }
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
