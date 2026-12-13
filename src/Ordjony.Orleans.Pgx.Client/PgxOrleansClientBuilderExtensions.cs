using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
        builder.Services.AddPgxOrleansDataSource(configure);
        return new PgxClientBuilder(builder.Services);
    }

    public static IPgxClientBuilder UsePgxOrleans(this IClientBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddPgxOrleansDataSource(configuration);
        return new PgxClientBuilder(builder.Services);
    }

    public static IPgxClientBuilder UsePgxOrleans(this IClientBuilder builder, NpgsqlDataSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddPgxOrleansDataSource(dataSource);
        return new PgxClientBuilder(builder.Services);
    }

    private sealed class PgxClientBuilder(IServiceCollection services) : IPgxClientBuilder
    {
        public IServiceCollection Services { get; } = services;
    }
}
