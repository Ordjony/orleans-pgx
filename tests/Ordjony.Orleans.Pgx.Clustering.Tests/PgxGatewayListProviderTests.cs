using Orleans.Configuration;
using Orleans.Runtime;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Clustering.Tests;

public sealed class PgxGatewayListProviderTests(PostgresFixture fixture)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetGateways_ShouldReturnActiveSilosWithProxyPort_WhenClusterHasMixedStatuses()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable("blue");
        var otherCluster = database.CreateTable("green");
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        await otherCluster.InitializeMembershipTableAsync(true, CancellationToken);
        await ClusteringDatabase.InsertAsync(table, ClusteringDatabase.CreateEntry(11111, SiloStatus.Active, proxyPort: 30001, generation: 5));
        await ClusteringDatabase.InsertAsync(table, ClusteringDatabase.CreateEntry(11112, SiloStatus.Active, proxyPort: 0));
        await ClusteringDatabase.InsertAsync(table, ClusteringDatabase.CreateEntry(11113, SiloStatus.Joining, proxyPort: 30003));
        await ClusteringDatabase.InsertAsync(table, ClusteringDatabase.CreateEntry(11114, SiloStatus.Dead, proxyPort: 30004));
        await ClusteringDatabase.InsertAsync(otherCluster, ClusteringDatabase.CreateEntry(11115, SiloStatus.Active, proxyPort: 30005));
        var provider = database.CreateGatewayListProvider("blue");
        await provider.InitializeGatewayListProviderAsync(CancellationToken);

        // Act
        var gateways = await provider.GetGatewaysAsync(CancellationToken);

        // Assert
        gateways.Should().Equal(new Uri("gwy.tcp://127.0.0.1:30001/5"));
    }

    [Fact]
    public async Task MaxStaleness_ShouldEqualGatewayListRefreshPeriod_WhenConfigured()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);

        // Act
        var provider = database.CreateGatewayListProvider("blue", new GatewayOptions { GatewayListRefreshPeriod = TimeSpan.FromSeconds(7) });

        // Assert
        provider.MaxStaleness.Should().Be(TimeSpan.FromSeconds(7));
    }
}
