using Microsoft.Extensions.DependencyInjection;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Registers Ordjony.Orleans.Pgx modules into a service collection.
/// </summary>
public interface IPgxOrleansBuilder
{
    IServiceCollection Services { get; }
}
