using System.Text.Json;
using Orleans;
using Orleans.Storage;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Storage.Tests;

public sealed class PgxGrainStorageTests(PostgresFixture fixture)
{
    private const string StateName = "counter";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReadStateAsync_ShouldSetRecordExistsFalse_WhenNoRowStored()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainState = new GrainState<CounterState>(new CounterState());

        // Act
        await database.Default.ReadStateAsync(StateName, StorageDatabase.CreateGrainId(), grainState, CancellationToken);

        // Assert
        grainState.RecordExists.Should().BeFalse();
        grainState.ETag.Should().BeNull();
    }

    [Fact]
    public async Task ReadStateAsync_ShouldResetStateToNewInstance_WhenNoRowStored()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var stale = new CounterState { Count = 5 };
        var grainState = new GrainState<CounterState>(stale) { ETag = "stale", RecordExists = true };

        // Act
        await database.Default.ReadStateAsync(StateName, StorageDatabase.CreateGrainId(), grainState, CancellationToken);

        // Assert
        grainState.State.Should().NotBeSameAs(stale);
        grainState.State.Should().BeEquivalentTo(new CounterState());
        grainState.ETag.Should().BeNull();
        grainState.RecordExists.Should().BeFalse();
    }

    [Fact]
    public async Task ReadStateAsync_ShouldThrow_WhenPayloadCannotBeDeserialized()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();
        await database.ExecuteAsync(
            $"INSERT INTO orln.grain_state VALUES ('{grainId}', '{StateName}', 'counter', '{{\"count\": \"not a number\"}}', 'etag-1', now())");
        var original = new CounterState { Count = 3 };
        var grainState = new GrainState<CounterState>(original);

        // Act
        var read = () => database.Default.ReadStateAsync(StateName, grainId, grainState, CancellationToken);

        // Assert
        await read.Should().ThrowAsync<JsonException>();
        grainState.State.Should().BeSameAs(original);
        grainState.ETag.Should().BeNull();
    }

    [Fact]
    public async Task WriteStateAsync_ShouldRoundTripState_WhenWrittenThenRead()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();
        var written = new GrainState<CounterState>(new CounterState { Count = 42, DisplayName = "answer", Color = Color.Green });

        // Act
        await database.Default.WriteStateAsync(StateName, grainId, written, CancellationToken);

        // Assert
        written.RecordExists.Should().BeTrue();
        written.ETag.Should().MatchRegex("^[0-9a-f]{32}$");
        var read = new GrainState<CounterState>(new CounterState());
        await database.Default.ReadStateAsync(StateName, grainId, read, CancellationToken);
        read.State.Should().BeEquivalentTo(written.State);
        read.ETag.Should().Be(written.ETag);
        read.RecordExists.Should().BeTrue();
    }

    [Fact]
    public async Task WriteStateAsync_ShouldStorePayloadAsQueryableJsonb_WhenWritten()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();
        var grainState = new GrainState<CounterState>(new CounterState { Count = 7, DisplayName = "seven", Color = Color.Green });

        // Act
        await database.Default.WriteStateAsync(StateName, grainId, grainState, CancellationToken);

        // Assert
        (await database.QueryScalarAsync<string>("SELECT jsonb_typeof(payload) FROM orln.grain_state")).Should().Be("object");
        (await database.QueryScalarAsync<int>("SELECT (payload->>'count')::int FROM orln.grain_state")).Should().Be(7);
        (await database.QueryScalarAsync<string>("SELECT payload->>'displayName' FROM orln.grain_state")).Should().Be("seven");
        (await database.QueryScalarAsync<string>("SELECT payload->>'color' FROM orln.grain_state")).Should().Be("Green");
        (await database.QueryScalarAsync<string>("SELECT grain_type FROM orln.grain_state")).Should().Be(grainId.Type.ToString());
    }

    [Fact]
    public async Task WriteStateAsync_ShouldThrowInconsistentStateException_WhenETagIsStale()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();
        var grainState = new GrainState<CounterState>(new CounterState { Count = 1 });
        await database.Default.WriteStateAsync(StateName, grainId, grainState, CancellationToken);
        var staleETag = grainState.ETag;
        await database.Default.WriteStateAsync(StateName, grainId, grainState, CancellationToken);
        var stale = new GrainState<CounterState>(new CounterState { Count = 2 }) { ETag = staleETag };

        // Act
        var write = () => database.Default.WriteStateAsync(StateName, grainId, stale, CancellationToken);

        // Assert
        var exception = (await write.Should().ThrowAsync<InconsistentStateException>()).Which;
        exception.StoredEtag.Should().Be(grainState.ETag);
        exception.CurrentEtag.Should().Be(staleETag);
        stale.ETag.Should().Be(staleETag);
    }

    [Fact]
    public async Task WriteStateAsync_ShouldThrowInconsistentStateException_WhenInsertingOverExistingRow()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();
        var first = new GrainState<CounterState>(new CounterState { Count = 1 });
        await database.Default.WriteStateAsync(StateName, grainId, first, CancellationToken);
        var second = new GrainState<CounterState>(new CounterState { Count = 2 });

        // Act
        var write = () => database.Default.WriteStateAsync(StateName, grainId, second, CancellationToken);

        // Assert
        var exception = (await write.Should().ThrowAsync<InconsistentStateException>()).Which;
        exception.StoredEtag.Should().Be(first.ETag);
        exception.CurrentEtag.Should().BeNull();
    }

    [Fact]
    public async Task WriteStateAsync_ShouldThrowInconsistentStateException_WhenRowDeletedAndETagSet()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainState = new GrainState<CounterState>(new CounterState()) { ETag = "gone" };

        // Act
        var write = () => database.Default.WriteStateAsync(StateName, StorageDatabase.CreateGrainId(), grainState, CancellationToken);

        // Assert
        var exception = (await write.Should().ThrowAsync<InconsistentStateException>()).Which;
        exception.StoredEtag.Should().BeNull();
        exception.CurrentEtag.Should().Be("gone");
    }

    [Fact]
    public async Task WriteStateAsync_ShouldUseProviderSerializerOptions_WhenNamedProviderConfigured()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var state = new CounterState { DisplayName = "named", Color = Color.Red };

        // Act
        await database.SnakeCase.WriteStateAsync("snake", StorageDatabase.CreateGrainId("snake"), new GrainState<CounterState>(state), CancellationToken);
        await database.Default.WriteStateAsync("camel", StorageDatabase.CreateGrainId("camel"), new GrainState<CounterState>(state), CancellationToken);

        // Assert
        (await database.QueryScalarAsync<string>("SELECT payload->>'display_name' FROM orln.grain_state WHERE state_name = 'snake'")).Should().Be("named");
        (await database.QueryScalarAsync<int>("SELECT (payload->>'color')::int FROM orln.grain_state WHERE state_name = 'snake'")).Should().Be(0);
        (await database.QueryScalarAsync<string>("SELECT payload->>'displayName' FROM orln.grain_state WHERE state_name = 'camel'")).Should().Be("named");
    }

    [Fact]
    public async Task WriteStateAsync_ShouldRoundTripPolymorphicState_WhenDerivedTypesDeclared()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();
        var written = new GrainState<Animal>(new Dog { Name = "Rex", IsGoodBoy = true });

        // Act
        await database.Default.WriteStateAsync("pet", grainId, written, CancellationToken);

        // Assert
        var read = new GrainState<Animal>(new Animal());
        await database.Default.ReadStateAsync("pet", grainId, read, CancellationToken);
        read.State.Should().BeOfType<Dog>().Which.Should().BeEquivalentTo(new Dog { Name = "Rex", IsGoodBoy = true });
        (await database.QueryScalarAsync<string>("SELECT payload->>'$kind' FROM orln.grain_state")).Should().Be("dog");
    }

    [Fact]
    public async Task WriteStateAsync_ShouldKeepStatesSeparate_WhenStateNamesDiffer()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();

        // Act
        await database.Default.WriteStateAsync("first", grainId, new GrainState<CounterState>(new CounterState { Count = 1 }), CancellationToken);
        await database.Default.WriteStateAsync("second", grainId, new GrainState<CounterState>(new CounterState { Count = 2 }), CancellationToken);

        // Assert
        var first = new GrainState<CounterState>();
        var second = new GrainState<CounterState>();
        await database.Default.ReadStateAsync("first", grainId, first, CancellationToken);
        await database.Default.ReadStateAsync("second", grainId, second, CancellationToken);
        first.State!.Count.Should().Be(1);
        second.State!.Count.Should().Be(2);
    }

    [Fact]
    public async Task ClearStateAsync_ShouldDeleteRow_WhenETagMatches()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();
        var grainState = new GrainState<CounterState>(new CounterState { Count = 9 });
        await database.Default.WriteStateAsync(StateName, grainId, grainState, CancellationToken);

        // Act
        await database.Default.ClearStateAsync(StateName, grainId, grainState, CancellationToken);

        // Assert
        (await database.QueryScalarAsync<long>("SELECT count(*) FROM orln.grain_state")).Should().Be(0);
        grainState.State.Should().BeEquivalentTo(new CounterState());
        grainState.ETag.Should().BeNull();
        grainState.RecordExists.Should().BeFalse();
    }

    [Fact]
    public async Task ClearStateAsync_ShouldThrowInconsistentStateException_WhenETagIsStale()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();
        var grainState = new GrainState<CounterState>(new CounterState());
        await database.Default.WriteStateAsync(StateName, grainId, grainState, CancellationToken);
        var stale = new GrainState<CounterState>(new CounterState()) { ETag = "stale" };

        // Act
        var clear = () => database.Default.ClearStateAsync(StateName, grainId, stale, CancellationToken);

        // Assert
        var exception = (await clear.Should().ThrowAsync<InconsistentStateException>()).Which;
        exception.StoredEtag.Should().Be(grainState.ETag);
        exception.CurrentEtag.Should().Be("stale");
        (await database.QueryScalarAsync<long>("SELECT count(*) FROM orln.grain_state")).Should().Be(1);
    }

    [Fact]
    public async Task ClearStateAsync_ShouldThrowInconsistentStateException_WhenRowExistsAndETagIsNull()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();
        var grainState = new GrainState<CounterState>(new CounterState());
        await database.Default.WriteStateAsync(StateName, grainId, grainState, CancellationToken);

        // Act
        var clear = () => database.Default.ClearStateAsync(StateName, grainId, new GrainState<CounterState>(new CounterState()), CancellationToken);

        // Assert
        (await clear.Should().ThrowAsync<InconsistentStateException>()).Which.StoredEtag.Should().Be(grainState.ETag);
    }

    [Fact]
    public async Task ClearStateAsync_ShouldSucceed_WhenNoRowAndETagIsNull()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainState = new GrainState<CounterState>(new CounterState { Count = 4 });

        // Act
        await database.Default.ClearStateAsync(StateName, StorageDatabase.CreateGrainId(), grainState, CancellationToken);

        // Assert
        grainState.State.Should().BeEquivalentTo(new CounterState());
        grainState.RecordExists.Should().BeFalse();
    }

    [Fact]
    public async Task ClearStateAsync_ShouldSucceed_WhenRowAlreadyDeleted()
    {
        // Arrange
        await using var database = await StorageDatabase.CreateAsync(fixture);
        var grainId = StorageDatabase.CreateGrainId();
        var grainState = new GrainState<CounterState>(new CounterState());
        await database.Default.WriteStateAsync(StateName, grainId, grainState, CancellationToken);
        await database.ExecuteAsync("DELETE FROM orln.grain_state");

        // Act
        var clear = () => database.Default.ClearStateAsync(StateName, grainId, grainState, CancellationToken);

        // Assert
        await clear.Should().NotThrowAsync();
        grainState.ETag.Should().BeNull();
        grainState.RecordExists.Should().BeFalse();
    }
}
