using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Registers Ordjony.Orleans.Pgx in a host that only applies migrations.
/// </summary>
public static class PgxOrleansServiceCollectionExtensions
{
    public static IPgxMigrationBuilder AddPgxOrleans(this IServiceCollection services, Action<PgxOrleansOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddPgxOrleansDataSource(configure);
        return CreateBuilder(services);
    }

    public static IPgxMigrationBuilder AddPgxOrleans(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddPgxOrleansDataSource(configuration);
        return CreateBuilder(services);
    }

    public static IPgxMigrationBuilder AddPgxOrleans(this IServiceCollection services, NpgsqlDataSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddPgxOrleansDataSource(dataSource);
        return CreateBuilder(services);
    }

    private static PgxMigrationBuilder CreateBuilder(IServiceCollection services)
    {
        services.TryAddSingleton<IPgxOrleansMigrator, PgxOrleansMigrator>();
        return new PgxMigrationBuilder(services);
    }
}
