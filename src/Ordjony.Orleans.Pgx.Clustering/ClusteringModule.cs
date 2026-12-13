using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Clustering;

internal sealed class ClusteringModule : IPgxOrleansModule
{
    public static ClusteringModule Instance { get; } = new();

    public string Name => "clustering";

    public IReadOnlyList<PgxMigrationScript> Scripts { get; } = PgxMigrationScripts.FromEmbeddedResources(typeof(ClusteringModule).Assembly);
}
