using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Ordjony.Orleans.Pgx.Migrations;

internal sealed partial class PgxOrleansMigrator(
    IEnumerable<IPgxOrleansModule> modules,
    [FromKeyedServices(PgxOrleansDefaults.ServiceKey)] NpgsqlDataSource dataSource,
    ILogger<PgxOrleansMigrator> logger) : IPgxOrleansMigrator
{
    // ASCII "orlnpgx0"; any fixed value works as long as no other application takes the same advisory lock.
    private const long AdvisoryLockKey = 0x6F726C6E_70677830;

    private const string HistoryTable = $"{PgxOrleansDefaults.Schema}.schema_migrations";

    private const string CreateHistoryTableSql = $"""
        CREATE SCHEMA IF NOT EXISTS {PgxOrleansDefaults.Schema};
        CREATE TABLE IF NOT EXISTS {HistoryTable} (
            module      text        NOT NULL,
            version     int         NOT NULL,
            name        text        NOT NULL,
            checksum    text        NOT NULL,
            applied_on  timestamptz NOT NULL,
            PRIMARY KEY (module, version)
        );
        """;

    private const string SelectAppliedSql = $"SELECT module, version, name, checksum FROM {HistoryTable} WHERE module = ANY(@modules)";

    private const string InsertAppliedSql = $"INSERT INTO {HistoryTable} (module, version, name, checksum, applied_on) VALUES (@module, @version, @name, @checksum, now())";

    public async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        var plan = LoadModules();
        if (plan.Count == 0)
        {
            throw new InvalidOperationException(
                "No Ordjony.Orleans.Pgx modules are registered, so there is nothing to migrate. "
                + "Register modules on the migration builder, for example AddPgxOrleans(...).AddClustering().");
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await CallAdvisoryLockFunctionAsync(connection, "pg_advisory_lock", cancellationToken);
        try
        {
            await ExecuteAsync(connection, CreateHistoryTableSql, cancellationToken);
            var applied = await ReadAppliedAsync(connection, plan, cancellationToken);
            foreach (var (module, script) in GetPending(plan, applied))
            {
                await ApplyAsync(connection, module, script, cancellationToken);
            }
        }
        finally
        {
            // Unlock even when cancelled: a pooled connection keeps session-level advisory locks until it is reused.
            await CallAdvisoryLockFunctionAsync(connection, "pg_advisory_unlock", CancellationToken.None);
        }
    }

    public async Task<IReadOnlyList<PendingMigration>> GetPendingMigrationsAsync(CancellationToken cancellationToken = default)
    {
        var plan = LoadModules();
        if (plan.Count == 0)
        {
            return [];
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var applied = await HistoryTableExistsAsync(connection, cancellationToken)
            ? await ReadAppliedAsync(connection, plan, cancellationToken)
            : [];

        return [.. GetPending(plan, applied).Select(pending => new PendingMigration(pending.Module, pending.Script.Version, pending.Script.Name))];
    }

    private List<ModulePlan> LoadModules()
    {
        var plan = new List<ModulePlan>();
        foreach (var module in modules)
        {
            if (plan.Any(existing => existing.Name == module.Name))
            {
                throw new PgxMigrationException($"More than one Ordjony.Orleans.Pgx module is registered with the name '{module.Name}'.");
            }

            var scripts = module.Scripts.OrderBy(script => script.Version).ToList();
            for (var index = 0; index < scripts.Count; index++)
            {
                if (scripts[index].Version != index + 1)
                {
                    throw new PgxMigrationException(
                        $"Migrations of module '{module.Name}' must be numbered 1, 2, 3, … without gaps or duplicates; found version {scripts[index].Version} at position {index + 1}.");
                }
            }

            plan.Add(new ModulePlan(module.Name, scripts));
        }

        return plan;
    }

    private static IEnumerable<(string Module, PgxMigrationScript Script)> GetPending(List<ModulePlan> plan, List<AppliedMigration> applied)
    {
        foreach (var module in plan)
        {
            var appliedVersions = new HashSet<int>();
            foreach (var row in applied.Where(row => row.Module == module.Name))
            {
                var script = module.Scripts.FirstOrDefault(script => script.Version == row.Version)
                             ?? throw new PgxMigrationException(
                                 $"Migration {row.Version:D4}_{row.Name} of module '{module.Name}' is applied to the database but is not in the package. "
                                 + "The package is older than the database schema.");

                if (MigrationChecksum.Compute(script.Sql) != row.Checksum)
                {
                    throw new PgxMigrationException(
                        $"Migration {row.Version:D4}_{row.Name} of module '{module.Name}' differs from the script that was applied to the database. "
                        + "Applied migrations must never change; ship the change as a new migration.");
                }

                appliedVersions.Add(row.Version);
            }

            foreach (var script in module.Scripts.Where(script => !appliedVersions.Contains(script.Version)))
            {
                yield return (module.Name, script);
            }
        }
    }

    private async Task ApplyAsync(NpgsqlConnection connection, string module, PgxMigrationScript script, CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await using (var command = new NpgsqlCommand(script.Sql, connection, transaction))
            {
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        catch (PostgresException exception)
        {
            throw new PgxMigrationException($"Migration {script.Version:D4}_{script.Name} of module '{module}' failed: {exception.MessageText}", exception);
        }

        await using (var command = new NpgsqlCommand(InsertAppliedSql, connection, transaction))
        {
            command.Parameters.AddWithValue("module", module);
            command.Parameters.AddWithValue("version", script.Version);
            command.Parameters.AddWithValue("name", script.Name);
            command.Parameters.AddWithValue("checksum", MigrationChecksum.Compute(script.Sql));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        LogMigrationApplied(module, script.Version, script.Name);
    }

    private static async Task<bool> HistoryTableExistsAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT to_regclass(@table) IS NOT NULL", connection);
        command.Parameters.AddWithValue("table", HistoryTable);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static async Task<List<AppliedMigration>> ReadAppliedAsync(NpgsqlConnection connection, List<ModulePlan> plan, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(SelectAppliedSql, connection);
        command.Parameters.AddWithValue("modules", plan.Select(module => module.Name).ToArray());

        var applied = new List<AppliedMigration>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            applied.Add(new AppliedMigration(reader.GetString(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3)));
        }

        return applied;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task CallAdvisoryLockFunctionAsync(NpgsqlConnection connection, string function, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand($"SELECT {function}(@key)", connection);
        command.Parameters.AddWithValue("key", AdvisoryLockKey);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applied migration {Version:D4}_{Name} of module '{Module}'")]
    private partial void LogMigrationApplied(string module, int version, string name);

    private sealed record ModulePlan(string Name, List<PgxMigrationScript> Scripts);

    private sealed record AppliedMigration(string Module, int Version, string Name, string Checksum);
}
