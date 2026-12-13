namespace Ordjony.Orleans.Pgx;

/// <summary>
/// A migration script not yet applied to the database.
/// </summary>
public sealed record PendingMigration(string Module, int Version, string Name);
