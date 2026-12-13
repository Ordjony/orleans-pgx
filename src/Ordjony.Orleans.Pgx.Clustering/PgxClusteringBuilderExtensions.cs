using Microsoft.Extensions.DependencyInjection;
using Orleans;
using Orleans.Messaging;
using Ordjony.Orleans.Pgx.Clustering;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Registers PostgreSQL clustering on a silo, a client or a migration host.
/// </summary>
public static class PgxClusteringBuilderExtensions
{
    /// <summary>
    /// Registers the PostgreSQL membership table and the clustering schema.
    /// </summary>
    public static IPgxSiloBuilder AddClustering(this IPgxSiloBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddModule(ClusteringModule.Instance);
        builder.Services.AddSingleton<IMembershipTable, PgxMembershipTable>();
        return builder;
    }

    /// <summary>
    /// Registers the PostgreSQL gateway list provider.
    /// </summary>
    public static IPgxClientBuilder AddClustering(this IPgxClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSingleton<IGatewayListProvider, PgxGatewayListProvider>();
        return builder;
    }

    /// <summary>
    /// Registers the clustering schema for migration.
    /// </summary>
    public static IPgxMigrationBuilder AddClustering(this IPgxMigrationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddModule(ClusteringModule.Instance);
    }
}
