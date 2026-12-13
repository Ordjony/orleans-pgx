using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Orleans;
using Orleans.Messaging;
using Orleans.Runtime.Messaging;
using Orleans.Runtime;
using Ordjony.Orleans.Pgx.EndToEnd.Tests.Grains;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.EndToEnd.Tests;

public sealed class PgxClusterEndToEndTests(PostgresFixture fixture)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(90);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Silos_ShouldFormClusterThroughMembershipTable_WhenTwoSilosStart()
    {
        // Arrange
        await using var cluster = await PgxTestCluster.StartAsync(fixture, initialSilosCount: 2);
        var management = cluster.Cluster.Client.GetGrain<IManagementGrain>(0);

        // Act
        var hosts = await management.GetHosts(true, CancellationToken);

        // Assert
        hosts.Should().HaveCount(2);
        (await ReadStatusesAsync(cluster.ConnectionString)).Values.Should().HaveCount(2).And.AllSatisfy(status => status.Should().Be(SiloStatus.Active));
    }

    [Fact]
    public async Task Silos_ShouldLeaveOtherSiloActive_WhenOneSiloStops()
    {
        // Arrange
        await using var cluster = await PgxTestCluster.StartAsync(fixture, initialSilosCount: 2);
        var stopped = cluster.Cluster.Silos[1];
        var remaining = cluster.Cluster.Silos[0];

        // Act
        await cluster.Cluster.StopSiloAsync(stopped, CancellationToken);

        // Assert
        await EventuallyAsync(async () =>
        {
            var statuses = await ReadStatusesAsync(cluster.ConnectionString);
            return statuses.GetValueOrDefault(stopped.SiloAddress) == SiloStatus.Dead
                   && statuses.GetValueOrDefault(remaining.SiloAddress) == SiloStatus.Active;
        });
        await EventuallyAsync(async () =>
        {
            var hosts = await cluster.Cluster.Client.GetGrain<IManagementGrain>(0).GetHosts(true, CancellationToken);
            return hosts.Keys.SequenceEqual([remaining.SiloAddress]);
        });
    }

    [Fact]
    public async Task Client_ShouldCallGrainThroughPgxGateways_WhenConnected()
    {
        // Arrange
        await using var cluster = await PgxTestCluster.StartAsync(fixture, initialSilosCount: 2);
        var client = cluster.Cluster.Client;

        // Act
        var count = await client.GetGrain<ICounterGrain>("client-call").IncrementAsync();

        // Assert
        count.Should().Be(1);
        var gatewayListProvider = client.ServiceProvider.GetRequiredService<IGatewayListProvider>();
        gatewayListProvider.GetType().FullName.Should().Be("Ordjony.Orleans.Pgx.Clustering.PgxGatewayListProvider");
        (await gatewayListProvider.GetGatewaysAsync(CancellationToken)).Should().HaveCount(2);
    }

    [Fact]
    public async Task Grain_ShouldReadBackState_WhenReactivated()
    {
        // Arrange
        await using var cluster = await PgxTestCluster.StartAsync(fixture, initialSilosCount: 1);
        var grain = cluster.Cluster.Client.GetGrain<ICounterGrain>("reactivated");
        await grain.IncrementAsync();
        await grain.IncrementAsync();
        var firstActivation = await grain.GetActivationIdAsync();

        // Act
        await grain.DeactivateAsync();
        await EventuallyAsync(async () => await grain.GetActivationIdAsync() != firstActivation);

        // Assert
        (await grain.GetAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Reminder_ShouldFireOnRemainingSilo_WhenFirstSiloStops()
    {
        // Arrange
        await using var cluster = await PgxTestCluster.StartAsync(fixture, initialSilosCount: 1);
        var first = cluster.Cluster.Silos[0];
        var key = Guid.NewGuid().ToString("N");
        var probe = cluster.Cluster.Client.GetGrain<IReminderProbeGrain>(key);
        await probe.StartAsync(TimeSpan.FromSeconds(2));
        await EventuallyAsync(() => Task.FromResult(ReminderTicks.For(key).Any(tick => tick.Silo == first.SiloAddress)));
        var second = await cluster.Cluster.StartAdditionalSiloAsync();
        await EventuallyAsync(async () =>
            (await cluster.Cluster.Client.GetGrain<IManagementGrain>(0).GetHosts(true, CancellationToken)).ContainsKey(second.SiloAddress));

        // Act
        await cluster.Cluster.StopSiloAsync(first, CancellationToken);
        var stoppedAt = DateTime.UtcNow;

        // Assert
        await EventuallyAsync(() => Task.FromResult(
            ReminderTicks.For(key).Any(tick => tick.Silo == second.SiloAddress && tick.At > stoppedAt)));
    }

    private static async Task<Dictionary<SiloAddress, SiloStatus>> ReadStatusesAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(CancellationToken);
        await using var command = new NpgsqlCommand("SELECT address, port, generation, status FROM orln.membership", connection);
        await using var reader = await command.ExecuteReaderAsync(CancellationToken);
        var statuses = new Dictionary<SiloAddress, SiloStatus>();
        while (await reader.ReadAsync(CancellationToken))
        {
            var silo = SiloAddress.New(System.Net.IPAddress.Parse(reader.GetString(0)), reader.GetInt32(1), reader.GetInt32(2));
            statuses[silo] = (SiloStatus)reader.GetInt32(3);
        }

        return statuses;
    }

    private static async Task EventuallyAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!await HoldsAsync(condition))
        {
            DateTime.UtcNow.Should().BeBefore(deadline, "the condition should hold within {0}", Timeout);
            await Task.Delay(TimeSpan.FromMilliseconds(250), CancellationToken);
        }
    }

    // Until its gateway list refreshes, the client can still route a call through a stopped silo's gateway.
    private static async Task<bool> HoldsAsync(Func<Task<bool>> condition)
    {
        try
        {
            return await condition();
        }
        catch (ConnectionFailedException)
        {
            return false;
        }
    }
}
