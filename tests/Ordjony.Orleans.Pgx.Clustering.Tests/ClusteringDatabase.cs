using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Orleans;
using Orleans.Configuration;
using Orleans.Runtime;
using Ordjony.Orleans.Pgx.Clustering;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Clustering.Tests;

internal sealed class ClusteringDatabase : IAsyncDisposable
{
    public static readonly DateTime BaseTime = new(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);

    private readonly PostgresDatabase database;

    private ClusteringDatabase(PostgresDatabase database)
    {
        this.database = database;
        DataSource = database.CreateDataSource();
    }

    public string ConnectionString => database.ConnectionString;

    public NpgsqlDataSource DataSource { get; }

    public static async Task<ClusteringDatabase> CreateAsync(PostgresFixture fixture)
    {
        var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);

        var services = new ServiceCollection();
        services.AddPgxOrleans(options => options.ConnectionString = database.ConnectionString).AddClustering();
        await using (var provider = services.BuildServiceProvider())
        {
            await provider.MigratePgxOrleansAsync(TestContext.Current.CancellationToken);
        }

        return new ClusteringDatabase(database);
    }

    public PgxMembershipTable CreateTable(string clusterId) =>
        new(DataSource, Options.Create(new ClusterOptions { ClusterId = clusterId }));

    public PgxGatewayListProvider CreateGatewayListProvider(string clusterId, GatewayOptions? gatewayOptions = null) =>
        new(DataSource, Options.Create(new ClusterOptions { ClusterId = clusterId }), Options.Create(gatewayOptions ?? new GatewayOptions()));

    public static MembershipEntry CreateEntry(int port, SiloStatus status = SiloStatus.Active, int proxyPort = 30000, int generation = 1) => new()
    {
        SiloAddress = SiloAddress.New(IPAddress.Loopback, port, generation),
        Status = status,
        ProxyPort = proxyPort,
        HostName = "host-1",
        SiloName = $"silo-{port}",
        RoleName = "role-1",
        UpdateZone = 1,
        FaultZone = 2,
        StartTime = BaseTime,
        IAmAliveTime = BaseTime,
        SuspectTimes = []
    };

    public static async Task<TableVersion> InsertAsync(IMembershipTable table, MembershipEntry entry)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var version = (await table.ReadAllAsync(cancellationToken)).Version;
        (await table.InsertRowAsync(entry, version.Next(), cancellationToken)).Should().BeTrue();
        return (await table.ReadAllAsync(cancellationToken)).Version;
    }

    public async ValueTask DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await database.DisposeAsync();
    }
}
