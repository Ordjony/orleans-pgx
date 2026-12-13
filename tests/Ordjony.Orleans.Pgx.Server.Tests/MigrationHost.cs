using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Server.Tests;

internal static class MigrationHost
{
    public static ServiceProvider Build(string connectionString, params IPgxOrleansModule[] modules)
    {
        var services = new ServiceCollection();
        var builder = services.AddPgxOrleans(options => options.ConnectionString = connectionString);
        foreach (var module in modules)
        {
            builder.AddModule(module);
        }

        return services.BuildServiceProvider();
    }

    public static async Task MigrateAsync(string connectionString, params IPgxOrleansModule[] modules)
    {
        await using var provider = Build(connectionString, modules);
        await provider.MigratePgxOrleansAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<IReadOnlyList<PendingMigration>> GetPendingAsync(string connectionString, params IPgxOrleansModule[] modules)
    {
        await using var provider = Build(connectionString, modules);
        return await provider.GetRequiredService<IPgxOrleansMigrator>().GetPendingMigrationsAsync(TestContext.Current.CancellationToken);
    }

    public static async Task<IReadOnlyList<HistoryRow>> ReadHistoryAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT module, version, name, checksum, applied_on FROM orln.schema_migrations ORDER BY module, version",
            connection);

        var rows = new List<HistoryRow>();
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            rows.Add(new HistoryRow(reader.GetString(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3), reader.GetDateTime(4)));
        }

        return rows;
    }

    public static async Task<bool> RelationExistsAsync(string connectionString, string qualifiedName)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("SELECT to_regclass(@name) IS NOT NULL", connection);
        command.Parameters.AddWithValue("name", qualifiedName);
        return (bool)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    public static async Task<bool> SchemaExistsAsync(string connectionString, string schema)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = @schema)", connection);
        command.Parameters.AddWithValue("schema", schema);
        return (bool)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}

internal sealed record HistoryRow(string Module, int Version, string Name, string Checksum, DateTime AppliedOn);
