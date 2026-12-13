using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Configuration;
using Orleans.Hosting;
using Orleans.TestingHost;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.EndToEnd.Tests;

/// <summary>
/// A test cluster whose silos and client use only the Ordjony.Orleans.Pgx providers against a freshly migrated database.
/// </summary>
internal sealed class PgxTestCluster : IAsyncDisposable
{
    private const string ConnectionStringKey = "PgxConnectionString";

    private readonly PostgresDatabase database;

    private PgxTestCluster(PostgresDatabase database, TestCluster cluster)
    {
        this.database = database;
        Cluster = cluster;
    }

    public TestCluster Cluster { get; }

    public string ConnectionString => database.ConnectionString;

    public static async Task<PgxTestCluster> StartAsync(PostgresFixture fixture, short initialSilosCount)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabaseAsync(cancellationToken);

        var services = new ServiceCollection();
        services.AddPgxOrleans(options => options.ConnectionString = database.ConnectionString)
            .AddClustering()
            .AddReminders()
            .AddGrainStorage();
        await using (var provider = services.BuildServiceProvider())
        {
            await provider.MigratePgxOrleansAsync(cancellationToken);
        }

        var builder = new TestClusterBuilder(initialSilosCount);
        builder.Options.UseTestClusterMembership = false;
        builder.Properties[ConnectionStringKey] = database.ConnectionString;
        builder.AddSiloBuilderConfigurator<SiloConfigurator>();
        builder.AddClientBuilderConfigurator<ClientConfigurator>();

        var cluster = builder.Build();
        await cluster.DeployAsync(cancellationToken);
        return new PgxTestCluster(database, cluster);
    }

    public async ValueTask DisposeAsync()
    {
        await Cluster.DisposeAsync();
        await database.DisposeAsync();
    }

    private sealed class SiloConfigurator : ISiloConfigurator
    {
        public void Configure(ISiloBuilder siloBuilder)
        {
            siloBuilder.Configure<ReminderOptions>(options =>
            {
                options.MinimumReminderPeriod = TimeSpan.FromSeconds(1);
                options.RefreshReminderListPeriod = TimeSpan.FromSeconds(5);
                options.ReminderLoadingWindow = TimeSpan.FromSeconds(10);
            });

            siloBuilder.UsePgxOrleans(options => options.ConnectionString = siloBuilder.Configuration[ConnectionStringKey])
                .AddClustering()
                .AddReminders()
                .AddGrainStorageAsDefault()
                .ValidateSchemaOnStartup();
        }
    }

    private sealed class ClientConfigurator : IClientBuilderConfigurator
    {
        public void Configure(IConfiguration configuration, IClientBuilder clientBuilder) =>
            clientBuilder.UsePgxOrleans(options => options.ConnectionString = configuration[ConnectionStringKey]).AddClustering();
    }
}
