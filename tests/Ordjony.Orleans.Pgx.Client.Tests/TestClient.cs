using Microsoft.Extensions.Hosting;
using Orleans.Hosting;

namespace Ordjony.Orleans.Pgx.Client.Tests;

internal static class TestClient
{
    public static IHost Build(Action<IClientBuilder> configure)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.UseOrleansClient(client =>
        {
            client.UseLocalhostClustering();
            configure(client);
        });

        return builder.Build();
    }
}
