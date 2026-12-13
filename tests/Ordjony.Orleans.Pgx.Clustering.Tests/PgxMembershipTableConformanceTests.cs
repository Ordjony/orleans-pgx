using Npgsql;
using Orleans.Clustering.TestKit;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Clustering.Tests;

/// <summary>
/// Runs the Orleans Clustering TestKit guarantees (G01–G27) and its generated model-based suite against the PostgreSQL membership table.
/// </summary>
public sealed class PgxMembershipTableConformanceTests(PostgresFixture fixture)
{
    private const string ProviderName = "OrdjonyPgx";

    // The seed Orleans' own repository uses for its generated conformance manifest.
    private const int Seed = 17;

    [Fact]
    public Task InsertRow_CurrentTableVersion_CommitsExactlyOneVersion() =>
        RunAsync((runner, token) => runner.InsertRow_CurrentTableVersion_CommitsExactlyOneVersion(token));

    [Fact]
    public Task UpdateRow_CurrentTokens_CommitsExactlyOneVersion() =>
        RunAsync((runner, token) => runner.UpdateRow_CurrentTokens_CommitsExactlyOneVersion(token));

    [Fact]
    public Task Reads_SameVersion_PreservesRetainedCanonicalFields() =>
        RunAsync((runner, token) => runner.Reads_SameVersion_PreservesRetainedCanonicalFields(token));

    [Fact]
    public Task Reads_MaySkipCommittedVersions_WithoutSkippingHistoryValidation() =>
        RunAsync((runner, token) => runner.Reads_MaySkipCommittedVersions_WithoutSkippingHistoryValidation(token));

    [Fact]
    public Task Lifecycle_DeadRemainsTerminalAfterCompaction_SuccessorUsesNewGeneration() =>
        RunAsync((runner, token) => runner.Lifecycle_DeadRemainsTerminalAfterCompaction_SuccessorUsesNewGeneration(token));

    [Fact]
    public Task UpdateIAmAlive_OwnerWrites_PreserveCanonicalFieldsAndTableVersion() =>
        RunAsync((runner, token) => runner.UpdateIAmAlive_OwnerWrites_PreserveCanonicalFieldsAndTableVersion(token));

    [Fact]
    public Task UpdateRow_TokensCapturedBeforeHeartbeat_CommitStatusChange() =>
        RunAsync((runner, token) => runner.UpdateRow_TokensCapturedBeforeHeartbeat_CommitStatusChange(token));

    [Fact]
    public Task UpdateRow_TokensCapturedBeforeHeartbeat_CommitVoteChange() =>
        RunAsync((runner, token) => runner.UpdateRow_TokensCapturedBeforeHeartbeat_CommitVoteChange(token));

    [Fact]
    public Task Handles_IndependentlyConstructed_ShareCommittedBackingState() =>
        RunAsync((runner, token) => runner.Handles_IndependentlyConstructed_ShareCommittedBackingState(token));

    [Fact]
    public Task InsertRow_StaleTableToken_ReturnsFalseWithoutSideEffects() =>
        RunAsync((runner, token) => runner.InsertRow_StaleTableToken_ReturnsFalseWithoutSideEffects(token));

    [Fact]
    public Task UpdateRow_StaleTableTokenWithCurrentRowToken_ReturnsFalseWithoutSideEffects() =>
        RunAsync((runner, token) => runner.UpdateRow_StaleTableTokenWithCurrentRowToken_ReturnsFalseWithoutSideEffects(token));

    [Fact]
    public Task UpdateRow_StaleSnapshotAfterSameRowCommit_ReturnsFalseWithoutSideEffects() =>
        RunAsync((runner, token) => runner.UpdateRow_StaleSnapshotAfterSameRowCommit_ReturnsFalseWithoutSideEffects(token));

    [Fact]
    public Task InsertRow_DuplicateIdentity_ReturnsFalseWithoutSideEffects() =>
        RunAsync((runner, token) => runner.InsertRow_DuplicateIdentity_ReturnsFalseWithoutSideEffects(token));

    [Fact]
    public Task UpdateRow_MissingIdentityWithRealToken_ReturnsFalseWithoutSideEffects() =>
        RunAsync((runner, token) => runner.UpdateRow_MissingIdentityWithRealToken_ReturnsFalseWithoutSideEffects(token));

    [Fact]
    public Task ReadRow_AndReadAll_AgreeForPresentAndAbsentIdentities() =>
        RunAsync((runner, token) => runner.ReadRow_AndReadAll_AgreeForPresentAndAbsentIdentities(token));

    [Fact]
    public Task Reads_RetainedObjectsRemainUnchangedAfterLaterWrites() =>
        RunAsync((runner, token) => runner.Reads_RetainedObjectsRemainUnchangedAfterLaterWrites(token));

    [Fact]
    public Task InsertRow_MutatingInputAndSuspectList_DoesNotMutateStoredState() =>
        RunAsync((runner, token) => runner.InsertRow_MutatingInputAndSuspectList_DoesNotMutateStoredState(token));

    [Fact]
    public Task UpdateRow_MutatingInputAndSuspectList_DoesNotMutateStoredState() =>
        RunAsync((runner, token) => runner.UpdateRow_MutatingInputAndSuspectList_DoesNotMutateStoredState(token));

    [Fact]
    public Task Reads_MutatingReturnedEntryAndSuspectList_DoesNotMutateStoredState() =>
        RunAsync((runner, token) => runner.Reads_MutatingReturnedEntryAndSuspectList_DoesNotMutateStoredState(token));

    [Fact]
    public Task ConcurrentCrossRowUpdates_SharedTableVersion_HaveExactlyOneWinner() =>
        RunAsync((runner, token) => runner.ConcurrentCrossRowUpdates_SharedTableVersion_HaveExactlyOneWinner(token));

    [Fact]
    public Task ConcurrentReadAll_ReturnsOnlyAtomicCommittedViews() =>
        RunAsync((runner, token) => runner.ConcurrentReadAll_ReturnsOnlyAtomicCommittedViews(token));

    [Fact]
    public Task ConcurrentReadRow_ReturnsOnlyAtomicCommittedViews() =>
        RunAsync((runner, token) => runner.ConcurrentReadRow_ReturnsOnlyAtomicCommittedViews(token));

    [Fact]
    public Task InitializeMembershipTable_RepeatedWithData_PreservesCommittedState() =>
        RunAsync((runner, token) => runner.InitializeMembershipTable_RepeatedWithData_PreservesCommittedState(token));

    [Fact]
    public Task Clusters_SharedBackendWithOverlappingSiloAddresses_AreIsolated() =>
        RunAsync((runner, token) => runner.Clusters_SharedBackendWithOverlappingSiloAddresses_AreIsolated(token));

    [Fact]
    public Task CleanupDefunctSiloEntries_RemovesOnlyStrictlyOldDeadRows() =>
        RunAsync((runner, token) => runner.CleanupDefunctSiloEntries_RemovesOnlyStrictlyOldDeadRows(token));

    [Fact]
    public Task DeleteMembershipTableEntries_DeletesOwnClusterAndPreservesOtherCluster() =>
        RunAsync((runner, token) => runner.DeleteMembershipTableEntries_DeletesOwnClusterAndPreservesOtherCluster(token));

    [Fact]
    public Task DeleteMembershipTableEntries_DifferentClusterId_NeverDeletesConfiguredCluster() =>
        RunAsync((runner, token) => runner.DeleteMembershipTableEntries_DifferentClusterId_NeverDeletesConfiguredCluster(token));

    [Fact]
    public async Task MembershipTable_ModelBased_GeneratedConformance()
    {
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        var runner = new MembershipTableModelBasedTestRunner(
            () => CreateFixture(database),
            new MembershipTableModelBasedConformanceOptions { ProviderName = ProviderName, Seed = Seed },
            WriteOutput);

        await runner.RunGeneratedConformanceTests(TestContext.Current.CancellationToken);
    }

    private async Task RunAsync(Func<MembershipTableTestRunner, CancellationToken, Task> scenario)
    {
        await using var database = await ClusteringDatabase.CreateAsync(fixture);
        await CreateFixture(database).RunAsync(
            (testFixture, cancellationToken) => scenario(new MembershipTableTestRunner(testFixture, Seed, WriteOutput), cancellationToken),
            TestContext.Current.CancellationToken);
    }

    private static MembershipTableTestFixture CreateFixture(ClusteringDatabase database) => new(
        ProviderName,
        clusterId => database.CreateTable(clusterId),
        (clusterId, cancellationToken) => IsClusterDeletedAsync(database.DataSource, clusterId, cancellationToken));

    private static async ValueTask<bool> IsClusterDeletedAsync(NpgsqlDataSource dataSource, string clusterId, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            "SELECT NOT EXISTS (SELECT 1 FROM orln.membership WHERE cluster_id = @cluster_id) "
            + "AND NOT EXISTS (SELECT 1 FROM orln.membership_version WHERE cluster_id = @cluster_id)");
        command.Parameters.AddWithValue("cluster_id", clusterId);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    private static void WriteOutput(string message) => TestContext.Current.TestOutputHelper?.WriteLine(message);
}
