namespace Ordjony.Orleans.Pgx.Migrations;

/// <summary>
/// One forward-only migration of a module.
/// </summary>
public sealed record PgxMigrationScript(int Version, string Name, string Sql);
