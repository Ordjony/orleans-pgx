using Microsoft.Extensions.Configuration;
using Npgsql;
using Orleans.Hosting;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Registers Ordjony.Orleans.Pgx on an external Orleans client.
/// </summary>
public static class PgxOrleansClientBuilderExtensions
{
    public static IPgxClientBuilder UsePgxOrleans(this IClientBuilder builder, Action<PgxOrleansOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        PgxOrleansRegistration.AddConnection(builder.Services, configure);
        return new PgxClientBuilder(builder.Services);
    }

    public static IPgxClientBuilder UsePgxOrleans(this IClientBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(builder);
        PgxOrleansRegistration.AddConnection(builder.Services, configuration);
        return new PgxClientBuilder(builder.Services);
    }

    public static IPgxClientBuilder UsePgxOrleans(this IClientBuilder builder, NpgsqlDataSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(builder);
        PgxOrleansRegistration.AddConnection(builder.Services, dataSource);
        return new PgxClientBuilder(builder.Services);
    }
}
