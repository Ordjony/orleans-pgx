using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Registers the keyed <see cref="NpgsqlDataSource" /> that every Ordjony.Orleans.Pgx module resolves.
/// </summary>
public static class PgxOrleansDataSourceServiceCollectionExtensions
{
    public static IServiceCollection AddPgxOrleansDataSource(this IServiceCollection services, Action<PgxOrleansOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        AddConfiguredDataSource(services).Configure(configure);
        return services;
    }

    public static IServiceCollection AddPgxOrleansDataSource(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        AddConfiguredDataSource(services).Bind(configuration);
        return services;
    }

    public static IServiceCollection AddPgxOrleansDataSource(this IServiceCollection services, NpgsqlDataSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(dataSource);
        EnsureFirstRegistration(services);
        services.AddKeyedSingleton(PgxOrleansDefaults.ServiceKey, dataSource);
        return services;
    }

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
