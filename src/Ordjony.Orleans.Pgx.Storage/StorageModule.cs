using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Storage;

internal sealed class StorageModule : IPgxOrleansModule
{
    public static StorageModule Instance { get; } = new();

    public string Name => "storage";

    public IReadOnlyList<PgxMigrationScript> Scripts { get; } = PgxMigrationScripts.FromEmbeddedResources(typeof(StorageModule).Assembly);
}
