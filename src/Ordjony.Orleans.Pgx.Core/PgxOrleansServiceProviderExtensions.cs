using Microsoft.Extensions.DependencyInjection;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Runs Ordjony.Orleans.Pgx migrations from a built host.
/// </summary>
public static class PgxOrleansServiceProviderExtensions
{
    public static async Task MigratePgxOrleansAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        await services.GetRequiredService<IPgxOrleansMigrator>().MigrateAsync(cancellationToken);
    }
}
