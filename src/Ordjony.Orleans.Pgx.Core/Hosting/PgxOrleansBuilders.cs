using Microsoft.Extensions.DependencyInjection;

namespace Ordjony.Orleans.Pgx.Hosting;

internal sealed class PgxSiloBuilder(IServiceCollection services) : IPgxSiloBuilder
{
    public IServiceCollection Services { get; } = services;
}

internal sealed class PgxClientBuilder(IServiceCollection services) : IPgxClientBuilder
{
    public IServiceCollection Services { get; } = services;
}

internal sealed class PgxMigrationBuilder(IServiceCollection services) : IPgxMigrationBuilder
{
    public IServiceCollection Services { get; } = services;
}
