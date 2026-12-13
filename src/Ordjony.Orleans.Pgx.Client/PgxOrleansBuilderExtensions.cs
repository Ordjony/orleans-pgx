using Microsoft.Extensions.DependencyInjection;
using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Extension points for packages that contribute an Ordjony.Orleans.Pgx module.
/// </summary>
public static class PgxOrleansBuilderExtensions
{
    /// <summary>
    /// Registers a module whose migrations the runner applies and the silo startup check inspects.
    /// </summary>
    public static TBuilder AddModule<TBuilder>(this TBuilder builder, IPgxOrleansModule module)
        where TBuilder : IPgxOrleansBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(module);
        ArgumentException.ThrowIfNullOrWhiteSpace(module.Name);

        var alreadyRegistered = builder.Services.Any(descriptor =>
            descriptor.ServiceType == typeof(IPgxOrleansModule)
            && descriptor.ImplementationInstance is IPgxOrleansModule registered
            && registered.Name == module.Name);

        if (!alreadyRegistered)
        {
            builder.Services.AddSingleton(module);
        }

        return builder;
    }
}
