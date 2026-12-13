namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Applies and inspects the migrations of the modules registered in the container.
/// </summary>
public interface IPgxOrleansMigrator
{
    Task MigrateAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PendingMigration>> GetPendingMigrationsAsync(CancellationToken cancellationToken = default);
}
