using Orleans.Runtime;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Reminders.Tests;

public sealed class PgxReminderTableTests(PostgresFixture fixture)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task UpsertRow_ShouldRoundTripEntry_WhenReminderInserted()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var entry = RemindersDatabase.CreateEntry(RemindersDatabase.CreateGrainId(1));
        entry.Period = TimeSpan.FromDays(2) + TimeSpan.FromMilliseconds(1500);

        // Act
        var etag = await database.Table.UpsertRow(entry, CancellationToken);

        // Assert
        var stored = await database.Table.ReadRow(entry.GrainId, entry.ReminderName, CancellationToken);
        stored.Should().NotBeNull();
        stored.GrainId.Should().Be(entry.GrainId);
        stored.ReminderName.Should().Be(entry.ReminderName);
        stored.StartAt.Should().Be(entry.StartAt);
        stored.StartAt.Kind.Should().Be(DateTimeKind.Utc);
        stored.Period.Should().Be(entry.Period);
        stored.ETag.Should().Be(etag);
    }

    [Fact]
    public async Task UpsertRow_ShouldReturnNewETag_WhenReminderUpdated()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var entry = RemindersDatabase.CreateEntry(RemindersDatabase.CreateGrainId(1));
        var firstETag = await database.Table.UpsertRow(entry, CancellationToken);
        entry.Period = TimeSpan.FromMinutes(10);

        // Act
        var secondETag = await database.Table.UpsertRow(entry, CancellationToken);

        // Assert
        secondETag.Should().NotBe(firstETag);
        var stored = await database.Table.ReadRow(entry.GrainId, entry.ReminderName, CancellationToken);
        stored!.ETag.Should().Be(secondETag);
        stored.Period.Should().Be(TimeSpan.FromMinutes(10));
    }

    [Fact]
    public async Task UpsertRow_ShouldInsertOnce_WhenCalledConcurrently()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var grainId = RemindersDatabase.CreateGrainId(1);

        // Act
        var etags = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => database.Table.UpsertRow(RemindersDatabase.CreateEntry(grainId), CancellationToken)));

        // Assert
        var stored = await database.Table.ReadRows(grainId, CancellationToken);
        stored.Reminders.Should().ContainSingle().Which.ETag.Should().BeOneOf(etags);
    }

    [Fact]
    public async Task UpsertRow_ShouldStoreUtc_WhenStartAtKindIsUnspecifiedOrLocal()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var unspecified = RemindersDatabase.CreateEntry(RemindersDatabase.CreateGrainId(1));
        unspecified.StartAt = DateTime.SpecifyKind(RemindersDatabase.BaseTime, DateTimeKind.Unspecified);
        var local = RemindersDatabase.CreateEntry(RemindersDatabase.CreateGrainId(2));
        local.StartAt = RemindersDatabase.BaseTime.ToLocalTime();

        // Act
        await database.Table.UpsertRow(unspecified, CancellationToken);
        await database.Table.UpsertRow(local, CancellationToken);

        // Assert
        (await database.Table.ReadRow(unspecified.GrainId, "tick", CancellationToken))!.StartAt.Should().Be(RemindersDatabase.BaseTime);
        (await database.Table.ReadRow(local.GrainId, "tick", CancellationToken))!.StartAt.Should().Be(RemindersDatabase.BaseTime);
    }

    [Fact]
    public async Task ReadRow_ShouldReturnNull_WhenReminderMissing()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        await database.Table.UpsertRow(RemindersDatabase.CreateEntry(RemindersDatabase.CreateGrainId(1), "other"), CancellationToken);

        // Act
        var stored = await database.Table.ReadRow(RemindersDatabase.CreateGrainId(1), "tick", CancellationToken);

        // Assert
        stored.Should().BeNull();
    }

    [Fact]
    public async Task ReadRows_ShouldReturnOnlyGrainReminders_WhenGrainIdGiven()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var grainId = RemindersDatabase.CreateGrainId(1);
        await database.Table.UpsertRow(RemindersDatabase.CreateEntry(grainId, "a"), CancellationToken);
        await database.Table.UpsertRow(RemindersDatabase.CreateEntry(grainId, "b"), CancellationToken);
        await database.Table.UpsertRow(RemindersDatabase.CreateEntry(RemindersDatabase.CreateGrainId(2), "a"), CancellationToken);

        // Act
        var data = await database.Table.ReadRows(grainId, CancellationToken);

        // Assert
        data.Reminders.Select(reminder => reminder.ReminderName).Should().BeEquivalentTo(["a", "b"]);
        data.Reminders.Should().OnlyContain(reminder => reminder.GrainId == grainId);
    }

    [Fact]
    public async Task RemoveRow_ShouldDeleteReminder_WhenETagMatches()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var entry = RemindersDatabase.CreateEntry(RemindersDatabase.CreateGrainId(1));
        var etag = await database.Table.UpsertRow(entry, CancellationToken);

        // Act
        var removed = await database.Table.RemoveRow(entry.GrainId, entry.ReminderName, etag!, CancellationToken);

        // Assert
        removed.Should().BeTrue();
        (await database.Table.ReadRow(entry.GrainId, entry.ReminderName, CancellationToken)).Should().BeNull();
    }

    [Fact]
    public async Task RemoveRow_ShouldReturnFalse_WhenETagIsStale()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var entry = RemindersDatabase.CreateEntry(RemindersDatabase.CreateGrainId(1));
        var staleETag = await database.Table.UpsertRow(entry, CancellationToken);
        await database.Table.UpsertRow(entry, CancellationToken);

        // Act
        var removed = await database.Table.RemoveRow(entry.GrainId, entry.ReminderName, staleETag!, CancellationToken);

        // Assert
        removed.Should().BeFalse();
        (await database.Table.ReadRow(entry.GrainId, entry.ReminderName, CancellationToken)).Should().NotBeNull();
    }

    [Fact]
    public async Task TestOnlyClearTable_ShouldDeleteAllReminders_WhenCalled()
    {
        // Arrange
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        await database.Table.UpsertRow(RemindersDatabase.CreateEntry(RemindersDatabase.CreateGrainId(1)), CancellationToken);
        await database.Table.UpsertRow(RemindersDatabase.CreateEntry(RemindersDatabase.CreateGrainId(2)), CancellationToken);

        // Act
        await database.Table.TestOnlyClearTable(CancellationToken);

        // Assert
        (await database.Table.ReadRows(0u, 0u, CancellationToken)).Reminders.Should().BeEmpty();
    }
}
