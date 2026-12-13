using System.Net;
using Orleans;
using Orleans.Runtime;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Clustering.Tests;

public sealed class PgxMembershipTableTests(PostgresFixture fixture)
{
    private const string ClusterId = "cluster-a";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task InitializeMembershipTable_ShouldCreateVersionRow_WhenClusterIsNew()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);

        // Act
        await table.InitializeMembershipTableAsync(true, CancellationToken);

        // Assert
        var data = await table.ReadAllAsync(CancellationToken);
        data.Version.Version.Should().Be(0);
        data.Version.VersionEtag.Should().Be("0");
        data.Members.Should().BeEmpty();
        (await table.InsertRowAsync(ClusteringDatabase.CreateEntry(11111), data.Version.Next(), CancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task InitializeMembershipTable_ShouldKeepVersion_WhenCalledTwice()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        await ClusteringDatabase.InsertAsync(table, ClusteringDatabase.CreateEntry(11111));

        // Act
        await table.InitializeMembershipTableAsync(true, CancellationToken);

        // Assert
        var data = await table.ReadAllAsync(CancellationToken);
        data.Version.Version.Should().Be(1);
        data.Members.Should().ContainSingle();
    }

    [Fact]
    public async Task InitializeMembershipTable_ShouldNotCreateVersionRow_WhenTryInitIsFalse()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);

        // Act
        await table.InitializeMembershipTableAsync(false, CancellationToken);

        // Assert
        var data = await table.ReadAllAsync(CancellationToken);
        data.Version.Version.Should().Be(0);
        (await table.InsertRowAsync(ClusteringDatabase.CreateEntry(11111), data.Version.Next(), CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task InsertRow_ShouldRoundTripEntry_WhenTableVersionIsCurrent()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var entry = ClusteringDatabase.CreateEntry(11111);
        entry.RoleName = null;
        entry.SuspectTimes = [Tuple.Create(SiloAddress.New(IPAddress.Loopback, 22222, 7), ClusteringDatabase.BaseTime.AddSeconds(5))];

        // Act
        await ClusteringDatabase.InsertAsync(table, entry);

        // Assert
        var data = await table.ReadRowAsync(entry.SiloAddress, CancellationToken);
        data.Version.Version.Should().Be(1);
        var (stored, etag) = data.Members.Should().ContainSingle().Subject;
        stored.Should().BeEquivalentTo(entry);
        etag.Should().MatchRegex("^[0-9a-f]{32}$");
    }

    [Fact]
    public async Task InsertRow_ShouldReturnFalse_WhenTableVersionIsStale()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var staleVersion = (await table.ReadAllAsync(CancellationToken)).Version;
        await ClusteringDatabase.InsertAsync(table, ClusteringDatabase.CreateEntry(11111));

        // Act
        var inserted = await table.InsertRowAsync(ClusteringDatabase.CreateEntry(11112), staleVersion.Next(), CancellationToken);

        // Assert
        inserted.Should().BeFalse();
        var data = await table.ReadAllAsync(CancellationToken);
        data.Members.Select(member => member.Item1.SiloAddress.Endpoint.Port).Should().Equal(11111);
        data.Version.Version.Should().Be(1);
    }

    [Fact]
    public async Task InsertRow_ShouldReturnFalse_WhenRowExists()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var version = await ClusteringDatabase.InsertAsync(table, ClusteringDatabase.CreateEntry(11111));

        // Act
        var inserted = await table.InsertRowAsync(ClusteringDatabase.CreateEntry(11111), version.Next(), CancellationToken);

        // Assert
        inserted.Should().BeFalse();
    }

    [Fact]
    public async Task InsertRow_ShouldNotBumpVersion_WhenRowExists()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var version = await ClusteringDatabase.InsertAsync(table, ClusteringDatabase.CreateEntry(11111));

        // Act
        await table.InsertRowAsync(ClusteringDatabase.CreateEntry(11111), version.Next(), CancellationToken);

        // Assert
        (await table.ReadAllAsync(CancellationToken)).Version.Should().Be(version);
    }

    [Fact]
    public async Task UpdateRow_ShouldPersistEntryAndReplaceETag_WhenETagMatches()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var entry = ClusteringDatabase.CreateEntry(11111, SiloStatus.Joining);
        await ClusteringDatabase.InsertAsync(table, entry);
        var before = await table.ReadRowAsync(entry.SiloAddress, CancellationToken);
        entry.Status = SiloStatus.Active;
        entry.SuspectTimes = [Tuple.Create(SiloAddress.New(IPAddress.Loopback, 22222, 7), ClusteringDatabase.BaseTime)];

        // Act
        var updated = await table.UpdateRowAsync(entry, before.Members[0].Item2, before.Version.Next(), CancellationToken);

        // Assert
        updated.Should().BeTrue();
        var after = await table.ReadRowAsync(entry.SiloAddress, CancellationToken);
        after.Version.Version.Should().Be(2);
        after.Members[0].Item1.Should().BeEquivalentTo(entry);
        after.Members[0].Item2.Should().NotBe(before.Members[0].Item2);
    }

    [Fact]
    public async Task UpdateRow_ShouldReturnFalse_WhenETagIsStale()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var entry = ClusteringDatabase.CreateEntry(11111);
        await ClusteringDatabase.InsertAsync(table, entry);
        var first = await table.ReadRowAsync(entry.SiloAddress, CancellationToken);
        (await table.UpdateRowAsync(entry, first.Members[0].Item2, first.Version.Next(), CancellationToken)).Should().BeTrue();
        var current = await table.ReadAllAsync(CancellationToken);

        // Act
        var updated = await table.UpdateRowAsync(entry, first.Members[0].Item2, current.Version.Next(), CancellationToken);

        // Assert
        updated.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateRow_ShouldNotBumpVersion_WhenETagIsStale()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var entry = ClusteringDatabase.CreateEntry(11111);
        var version = await ClusteringDatabase.InsertAsync(table, entry);

        // Act
        await table.UpdateRowAsync(entry, "stale", version.Next(), CancellationToken);

        // Assert
        (await table.ReadAllAsync(CancellationToken)).Version.Should().Be(version);
    }

    [Fact]
    public async Task UpdateRow_ShouldReturnFalse_WhenRowMissing()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var version = (await table.ReadAllAsync(CancellationToken)).Version;

        // Act
        var updated = await table.UpdateRowAsync(ClusteringDatabase.CreateEntry(11111), "missing", version.Next(), CancellationToken);

        // Assert
        updated.Should().BeFalse();
        (await table.ReadAllAsync(CancellationToken)).Version.Should().Be(version);
    }

    [Fact]
    public async Task UpdateRow_ShouldSucceedForOneWriter_WhenTwoWritersRace()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        var rival = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var entry = ClusteringDatabase.CreateEntry(11111);
        await ClusteringDatabase.InsertAsync(table, entry);

        for (var round = 0; round < 20; round++)
        {
            var read = await table.ReadRowAsync(entry.SiloAddress, CancellationToken);
            var (_, etag) = read.Members[0];

            // Act
            var results = await Task.WhenAll(
                table.UpdateRowAsync(entry, etag, read.Version.Next(), CancellationToken),
                rival.UpdateRowAsync(entry, etag, read.Version.Next(), CancellationToken));

            // Assert
            results.Should().ContainSingle(succeeded => succeeded, "round {0}", round);
            (await table.ReadAllAsync(CancellationToken)).Version.Version.Should().Be(read.Version.Version + 1);
        }
    }

    [Fact]
    public async Task ReadAll_ShouldReturnOnlyOwnCluster_WhenTwoClustersShareDatabase()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var blue = database.CreateTable("blue");
        var green = database.CreateTable("green");
        await blue.InitializeMembershipTableAsync(true, CancellationToken);
        await green.InitializeMembershipTableAsync(true, CancellationToken);
        await ClusteringDatabase.InsertAsync(blue, ClusteringDatabase.CreateEntry(11111));
        await ClusteringDatabase.InsertAsync(green, ClusteringDatabase.CreateEntry(11111));
        await ClusteringDatabase.InsertAsync(green, ClusteringDatabase.CreateEntry(11112));

        // Act
        var blueData = await blue.ReadAllAsync(CancellationToken);
        var greenData = await green.ReadAllAsync(CancellationToken);

        // Assert
        blueData.Members.Should().ContainSingle();
        blueData.Version.Version.Should().Be(1);
        greenData.Members.Should().HaveCount(2);
        greenData.Version.Version.Should().Be(2);
    }

    [Fact]
    public async Task ReadRow_ShouldReturnVersionWithoutMembers_WhenSiloMissing()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var version = await ClusteringDatabase.InsertAsync(table, ClusteringDatabase.CreateEntry(11111));

        // Act
        var data = await table.ReadRowAsync(SiloAddress.New(IPAddress.Loopback, 11112, 1), CancellationToken);

        // Assert
        data.Members.Should().BeEmpty();
        data.Version.Should().Be(version);
    }

    [Fact]
    public async Task UpdateIAmAlive_ShouldNotChangeVersionOrETag_WhenCalled()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        var entry = ClusteringDatabase.CreateEntry(11111);
        await ClusteringDatabase.InsertAsync(table, entry);
        var before = await table.ReadRowAsync(entry.SiloAddress, CancellationToken);
        entry.IAmAliveTime = ClusteringDatabase.BaseTime.AddMinutes(1);

        // Act
        await table.UpdateIAmAliveAsync(entry, CancellationToken);

        // Assert
        var after = await table.ReadRowAsync(entry.SiloAddress, CancellationToken);
        after.Members[0].Item1.IAmAliveTime.Should().Be(entry.IAmAliveTime);
        after.Members[0].Item2.Should().Be(before.Members[0].Item2);
        after.Version.Should().Be(before.Version);
        (await table.UpdateRowAsync(entry, before.Members[0].Item2, before.Version.Next(), CancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task CleanupDefunctSiloEntries_ShouldDeleteOnlyDeadOldEntries_WhenCalled()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        var otherCluster = database.CreateTable("other");
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        await otherCluster.InitializeMembershipTableAsync(true, CancellationToken);
        var cutoff = ClusteringDatabase.BaseTime.AddMinutes(10);

        var deadOld = ClusteringDatabase.CreateEntry(11111, SiloStatus.Dead);
        var deadRecent = ClusteringDatabase.CreateEntry(11112, SiloStatus.Dead);
        deadRecent.IAmAliveTime = cutoff.AddMinutes(1);
        var activeOld = ClusteringDatabase.CreateEntry(11113);
        var deadRecentlyStarted = ClusteringDatabase.CreateEntry(11114, SiloStatus.Dead);
        deadRecentlyStarted.StartTime = cutoff.AddMinutes(1);
        var deadRecentlyVoted = ClusteringDatabase.CreateEntry(11115, SiloStatus.Dead);
        deadRecentlyVoted.SuspectTimes = [Tuple.Create(SiloAddress.New(IPAddress.Loopback, 22222, 7), cutoff.AddMinutes(1))];
        var deadAtCutoff = ClusteringDatabase.CreateEntry(11116, SiloStatus.Dead);
        deadAtCutoff.IAmAliveTime = cutoff;
        foreach (var entry in new[] { deadOld, deadRecent, activeOld, deadRecentlyStarted, deadRecentlyVoted, deadAtCutoff })
        {
            await ClusteringDatabase.InsertAsync(table, entry);
        }

        await ClusteringDatabase.InsertAsync(otherCluster, ClusteringDatabase.CreateEntry(11111, SiloStatus.Dead));

        // Act
        await table.CleanupDefunctSiloEntriesAsync(new DateTimeOffset(cutoff), CancellationToken);

        // Assert
        (await table.ReadAllAsync(CancellationToken)).Members.Select(member => member.Item1.SiloAddress.Endpoint.Port)
            .Should().BeEquivalentTo([11112, 11113, 11114, 11115, 11116]);
        (await otherCluster.ReadAllAsync(CancellationToken)).Members.Should().ContainSingle();
    }

    [Fact]
    public async Task CleanupDefunctSiloEntries_ShouldDeleteRowAtCutoff_WhenCutoffIsOneTickLater()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var table = database.CreateTable(ClusterId);
        await table.InitializeMembershipTableAsync(true, CancellationToken);
        await ClusteringDatabase.InsertAsync(table, ClusteringDatabase.CreateEntry(11111, SiloStatus.Dead));

        // Act
        await table.CleanupDefunctSiloEntriesAsync(new DateTimeOffset(ClusteringDatabase.BaseTime.AddTicks(1)), CancellationToken);

        // Assert
        (await table.ReadAllAsync(CancellationToken)).Members.Should().BeEmpty();
    }

    [Fact]
    public async Task DeleteMembershipTableEntries_ShouldDeleteOnlyGivenCluster_WhenCalled()
    {
        // Arrange
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var blue = database.CreateTable("blue");
        var green = database.CreateTable("green");
        await blue.InitializeMembershipTableAsync(true, CancellationToken);
        await green.InitializeMembershipTableAsync(true, CancellationToken);
        await ClusteringDatabase.InsertAsync(blue, ClusteringDatabase.CreateEntry(11111));
        await ClusteringDatabase.InsertAsync(green, ClusteringDatabase.CreateEntry(11111));

        // Act
        await blue.DeleteMembershipTableEntriesAsync("blue", CancellationToken);

        // Assert
        var blueData = await blue.ReadAllAsync(CancellationToken);
        blueData.Members.Should().BeEmpty();
        blueData.Version.Version.Should().Be(0);
        (await green.ReadAllAsync(CancellationToken)).Members.Should().ContainSingle();
    }
}
