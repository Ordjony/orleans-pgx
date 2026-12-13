using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Hosting;
using Orleans.Hosting;

namespace Ordjony.Orleans.Pgx.Server.Tests;

internal static class TestSilo
{
    public static IHost Build(Action<ISiloBuilder> configure)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.UseOrleans(silo =>
        {
            var clusterId = Guid.NewGuid().ToString("N");
            silo.UseLocalhostClustering(GetFreePort(), GetFreePort(), serviceId: clusterId, clusterId: clusterId);
            configure(silo);
        });

        return builder.Build();
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
