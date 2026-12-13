using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx;

internal static class PgxOrleansRegistration
{
    public static void AddConnection(IServiceCollection services, Action<PgxOrleansOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        AddConfiguredDataSource(services).Configure(configure);
    }

    public static void AddConnection(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        AddConfiguredDataSource(services).Bind(configuration);
    }

    public static void AddConnection(IServiceCollection services, NpgsqlDataSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        EnsureFirstRegistration(services);
        services.AddKeyedSingleton(PgxOrleansDefaults.ServiceKey, dataSource);
    }

    public static void AddMigrator(IServiceCollection services) =>
        services.TryAddSingleton<IPgxOrleansMigrator, PgxOrleansMigrator>();

    private static OptionsBuilder<PgxOrleansOptions> AddConfiguredDataSource(IServiceCollection services)
    {
        EnsureFirstRegistration(services);
        services.AddKeyedSingleton(PgxOrleansDefaults.ServiceKey, static (provider, _) => BuildDataSource(provider));
        return services.AddOptionsWithValidateOnStart<PgxOrleansOptions, PgxOrleansOptionsValidator>();
    }

    private static NpgsqlDataSource BuildDataSource(IServiceProvider provider)
    {
        var options = provider.GetRequiredService<IOptions<PgxOrleansOptions>>().Value;
        var builder = new NpgsqlDataSourceBuilder(options.ConnectionString);
        builder.UseLoggerFactory(provider.GetService<ILoggerFactory>());
        options.ConfigureDataSource?.Invoke(builder);
        return builder.Build();
    }

    private static void EnsureFirstRegistration(IServiceCollection services)
    {
        if (services.Any(descriptor => descriptor.ServiceType == typeof(PgxOrleansMarker)))
        {
            throw new InvalidOperationException("Ordjony.Orleans.Pgx is already registered on this service collection; call UsePgxOrleans or AddPgxOrleans once.");
        }

        services.AddSingleton<PgxOrleansMarker>();
        services.AddLogging();
    }

    private sealed class PgxOrleansMarker;
}
