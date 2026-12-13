using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Orleans;
using Orleans.Hosting;
using Orleans.Runtime;
using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Registers Ordjony.Orleans.Pgx on an Orleans silo.
/// </summary>
public static class PgxOrleansSiloBuilderExtensions
{
    public static IPgxSiloBuilder UsePgxOrleans(this ISiloBuilder builder, Action<PgxOrleansOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        PgxOrleansRegistration.AddConnection(builder.Services, configure);
        return CreateBuilder(builder.Services);
    }

    public static IPgxSiloBuilder UsePgxOrleans(this ISiloBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(builder);
        PgxOrleansRegistration.AddConnection(builder.Services, configuration);
        return CreateBuilder(builder.Services);
    }

    public static IPgxSiloBuilder UsePgxOrleans(this ISiloBuilder builder, NpgsqlDataSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(builder);
        PgxOrleansRegistration.AddConnection(builder.Services, dataSource);
        return CreateBuilder(builder.Services);
    }

    /// <summary>
    /// Fails silo startup, before the silo joins the cluster, when the silo's modules have migrations the database lacks.
    /// </summary>
    public static IPgxSiloBuilder ValidateSchemaOnStartup(this IPgxSiloBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ILifecycleParticipant<ISiloLifecycle>, PgxSchemaStartupValidator>());
        return builder;
    }

    private static PgxSiloBuilder CreateBuilder(IServiceCollection services)
    {
        PgxOrleansRegistration.AddMigrator(services);
        return new PgxSiloBuilder(services);
    }
}
