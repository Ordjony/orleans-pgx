namespace Ordjony.Orleans.Pgx;

/// <summary>
/// A silo found migrations of its modules that the migration host has not applied yet.
/// </summary>
public sealed class PgxSchemaNotMigratedException : PgxMigrationException
{
    public PgxSchemaNotMigratedException()
    {
    }

    public PgxSchemaNotMigratedException(string message)
        : base(message)
    {
    }

    public PgxSchemaNotMigratedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public PgxSchemaNotMigratedException(IReadOnlyList<PendingMigration> pendingMigrations)
        : base(FormatMessage(pendingMigrations))
    {
        PendingMigrations = pendingMigrations;
    }

    public IReadOnlyList<PendingMigration> PendingMigrations { get; } = [];

    private static string FormatMessage(IReadOnlyList<PendingMigration> pendingMigrations) =>
        "The database schema is behind the Ordjony.Orleans.Pgx packages. Run the migration host before starting the silo. Pending migrations: "
        + string.Join(", ", pendingMigrations.Select(migration => $"{migration.Module} {migration.Version:D4}_{migration.Name}"))
        + ".";
}
