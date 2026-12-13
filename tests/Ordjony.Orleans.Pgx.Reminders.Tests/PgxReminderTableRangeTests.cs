using Orleans.Runtime;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Reminders.Tests;

public sealed class PgxReminderTableRangeTests(PostgresFixture fixture)
{
    private const int GrainCount = 200;

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReadRows_ShouldReturnHashesInHalfOpenRange_WhenBeginIsLessThanEnd()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var ring = await SeedRingAsync(database);

        // Act
        var data = await database.Table.ReadRows(ring[10].Hash, ring[20].Hash, CancellationToken);

        // Assert
        data.Reminders.Select(reminder => reminder.GrainId).Should().BeEquivalentTo(ring[11..21].Select(member => member.GrainId));
    }

    [Fact]
    public async Task ReadRows_ShouldIncludeWrappedHashes_WhenBeginIsGreaterThanEnd()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var ring = await SeedRingAsync(database);

        // Act
        var data = await database.Table.ReadRows(ring[180].Hash, ring[20].Hash, CancellationToken);

        // Assert
        var expected = ring[181..].Concat(ring[..21]).Select(member => member.GrainId);
        data.Reminders.Select(reminder => reminder.GrainId).Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task ReadRows_ShouldReturnWholeRing_WhenBeginEqualsEnd()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var ring = await SeedRingAsync(database);

        // Act
        var data = await database.Table.ReadRows(ring[50].Hash, ring[50].Hash, CancellationToken);

        // Assert
        data.Reminders.Should().HaveCount(GrainCount);
    }

    [Fact]
    public async Task ReadRows_ShouldHandleHashesAboveIntMaxValue_WhenRangeSpansThem()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var ring = await SeedRingAsync(database);
        var firstAboveIntMax = Array.FindIndex(ring, member => member.Hash > int.MaxValue);
        var begin = firstAboveIntMax - 3;
        var end = firstAboveIntMax + 3;

        // Act
        var data = await database.Table.ReadRows(ring[begin].Hash, ring[end].Hash, CancellationToken);

        // Assert
        data.Reminders.Select(reminder => reminder.GrainId).Should().BeEquivalentTo(ring[(begin + 1)..(end + 1)].Select(member => member.GrainId));
        data.Reminders.Should().Contain(reminder => reminder.GrainId.GetUniformHashCode() > int.MaxValue);
    }

    private static async Task<RingMember[]> SeedRingAsync(RemindersDatabase database)
    {
        var ring = Enumerable.Range(0, GrainCount)
            .Select(RemindersDatabase.CreateGrainId)
            .Select(grainId => new RingMember(grainId, grainId.GetUniformHashCode()))
            .OrderBy(member => member.Hash)
            .ToArray();

        ring.Select(member => member.Hash).Should().OnlyHaveUniqueItems();
        ring.Should().Contain(member => member.Hash > int.MaxValue).And.Contain(member => member.Hash <= int.MaxValue);

        foreach (var member in ring)
        {
            await database.Table.UpsertRow(RemindersDatabase.CreateEntry(member.GrainId), CancellationToken);
        }

        return ring;
    }

    private sealed record RingMember(GrainId GrainId, uint Hash);
}
