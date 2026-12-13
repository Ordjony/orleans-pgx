using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Orleans;
using Orleans.Configuration;
using Orleans.Hosting;
using Orleans.Messaging;
using Orleans.Runtime;
using Ordjony.Orleans.Pgx.Clustering;
using Ordjony.Orleans.Pgx.Migrations;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Clustering.Tests;

public sealed class PgxClusteringRegistrationTests(PostgresFixture fixture)
{
    private const string ConnectionString = "Host=localhost;Database=orleans";

    [Fact]
    public void AddClustering_ShouldRegisterGatewayListProvider_WhenClientUsesClientPackageOnly()
    {
        // Arrange
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.UseOrleansClient(client => client.UsePgxOrleans(options => options.ConnectionString = ConnectionString).AddClustering());

        // Act
        using var host = builder.Build();

        // Assert
        host.Services.GetRequiredService<IGatewayListProvider>().Should().BeOfType<PgxGatewayListProvider>();
        host.Services.GetServices<IPgxOrleansModule>().Should().BeEmpty();
        typeof(PgxGatewayListProvider).Assembly.GetReferencedAssemblies().Select(assembly => assembly.Name)
            .Should().NotContain(["Orleans.Runtime", "Ordjony.Orleans.Pgx.Server"]);
    }

    [Fact]
    public void AddClustering_ShouldRegisterMembershipTableAndModule_WhenSiloConfigured()
    {
        // Arrange
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.UseOrleans(silo => silo.UsePgxOrleans(options => options.ConnectionString = ConnectionString).AddClustering());

        // Act
        using var host = builder.Build();

        // Assert
        host.Services.GetRequiredService<IMembershipTable>().Should().BeOfType<PgxMembershipTable>();
        host.Services.GetServices<IPgxOrleansModule>().Select(module => module.Name).Should().Equal("clustering");
    }

    [Fact]
    public void AddClustering_ShouldRegisterModuleOnly_WhenMigrationHostConfigured()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddPgxOrleans(options => options.ConnectionString = ConnectionString).AddClustering().AddClustering();

        // Assert
        using var provider = services.BuildServiceProvider();
        provider.GetServices<IPgxOrleansModule>().Select(module => module.Name).Should().Equal("clustering");
        provider.GetService<IMembershipTable>().Should().BeNull();
        provider.GetService<IGatewayListProvider>().Should().BeNull();
    }

    [Fact]
    public void Scripts_ShouldHaveContiguousVersions_WhenEmbedded()
    {
        // Act
        var versions = ClusteringModule.Instance.Scripts.Select(script => script.Version);

        // Assert
        versions.Should().Equal(Enumerable.Range(1, ClusteringModule.Instance.Scripts.Count));
        versions.Should().NotBeEmpty();
    }

    [Fact]
    public async Task AddClustering_ShouldJoinSiloAsActiveMember_WhenSiloStarts()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var clusterId = Guid.NewGuid().ToString("N");
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.UseOrleans(silo =>
        {
            silo.Configure<ClusterOptions>(options => (options.ClusterId, options.ServiceId) = (clusterId, clusterId));
            silo.Configure<EndpointOptions>(options =>
            {
                options.AdvertisedIPAddress = IPAddress.Loopback;
                options.SiloPort = GetFreePort();
                options.GatewayPort = GetFreePort();
            });
            silo.UsePgxOrleans(options => options.ConnectionString = database.ConnectionString)
                .AddClustering()
                .ValidateSchemaOnStartup();
        });
        using var host = builder.Build();

        // Act
        await host.StartAsync(cancellationToken);

        // Assert
        var data = await database.CreateTable(clusterId).ReadAllAsync(cancellationToken);
        data.Members.Should().ContainSingle().Which.Item1.Status.Should().Be(SiloStatus.Active);
        await host.StopAsync(cancellationToken);
        (await database.CreateTable(clusterId).ReadAllAsync(cancellationToken)).Members.Should().ContainSingle()
            .Which.Item1.Status.Should().Be(SiloStatus.Dead);
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
