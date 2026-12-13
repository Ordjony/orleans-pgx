using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Reminders;

internal sealed class RemindersModule : IPgxOrleansModule
{
    public static RemindersModule Instance { get; } = new();

    public string Name => "reminders";

    public IReadOnlyList<PgxMigrationScript> Scripts { get; } = PgxMigrationScripts.FromEmbeddedResources(typeof(RemindersModule).Assembly);
}
