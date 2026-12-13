namespace Ordjony.Orleans.Pgx.Migrations;

/// <summary>
/// A unit of schema, such as clustering or reminders, whose migrations the runner applies and tracks.
/// </summary>
public interface IPgxOrleansModule
{
    string Name { get; }

    IReadOnlyList<PgxMigrationScript> Scripts { get; }
}
