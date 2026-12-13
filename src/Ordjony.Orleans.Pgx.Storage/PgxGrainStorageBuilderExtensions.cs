using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Orleans.Providers;
using Orleans.Runtime.Hosting;
using Orleans.Serialization.Serializers;
using Ordjony.Orleans.Pgx.Storage;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Registers PostgreSQL grain storage on a silo or a migration host.
/// </summary>
public static class PgxGrainStorageBuilderExtensions
{
    /// <summary>
    /// Registers PostgreSQL grain storage as the silo's default storage provider.
    /// </summary>
    public static IPgxSiloBuilder AddGrainStorageAsDefault(this IPgxSiloBuilder builder, Action<PgxGrainStorageOptions>? configure = null) =>
        builder.AddGrainStorage(ProviderConstants.DEFAULT_STORAGE_PROVIDER_NAME, configure);

    /// <summary>
    /// Registers a named PostgreSQL grain storage provider and the storage schema.
    /// </summary>
    public static IPgxSiloBuilder AddGrainStorage(this IPgxSiloBuilder builder, string name, Action<PgxGrainStorageOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        builder.AddModule(StorageModule.Instance);

        var options = builder.Services.AddOptionsWithValidateOnStart<PgxGrainStorageOptions, PgxGrainStorageOptionsValidator>(name);
        if (configure is not null)
        {
            options.Configure(configure);
        }

        StorageProviderExtensions.AddGrainStorage(builder.Services, name, static (provider, storageName) => new PgxGrainStorage(
            storageName,
            provider.GetRequiredKeyedService<NpgsqlDataSource>(PgxOrleansDefaults.ServiceKey),
            provider.GetRequiredService<IOptionsMonitor<PgxGrainStorageOptions>>().Get(storageName),
            provider.GetRequiredService<IActivatorProvider>(),
            provider.GetRequiredService<ILogger<PgxGrainStorage>>()));

        return builder;
    }

    /// <summary>
    /// Registers the storage schema for migration.
    /// </summary>
    public static IPgxMigrationBuilder AddGrainStorage(this IPgxMigrationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddModule(StorageModule.Instance);
    }
}
