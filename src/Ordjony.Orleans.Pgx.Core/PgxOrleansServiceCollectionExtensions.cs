using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Registers Ordjony.Orleans.Pgx in a host that only applies migrations.
/// </summary>
public static class PgxOrleansServiceCollectionExtensions
{
    public static IPgxMigrationBuilder AddPgxOrleans(this IServiceCollection services, Action<PgxOrleansOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        PgxOrleansRegistration.AddConnection(services, configure);
        return CreateBuilder(services);
    }

    public static IPgxMigrationBuilder AddPgxOrleans(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        PgxOrleansRegistration.AddConnection(services, configuration);
        return CreateBuilder(services);
    }

    public static IPgxMigrationBuilder AddPgxOrleans(this IServiceCollection services, NpgsqlDataSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(services);
        PgxOrleansRegistration.AddConnection(services, dataSource);
        return CreateBuilder(services);
    }

    private static PgxMigrationBuilder CreateBuilder(IServiceCollection services)
    {
        PgxOrleansRegistration.AddMigrator(services);
        return new PgxMigrationBuilder(services);
    }
}
