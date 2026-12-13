using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ordjony.Orleans.Pgx.Migrations;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Core.Tests;

public sealed class PgxOrleansMigratorTests(PostgresFixture fixture)
{
    [Fact]
    public async Task MigrateAsync_ShouldCreateSchemaAndHistoryTable_WhenDatabaseIsEmpty()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);

        // Act
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha());

        // Assert
        var history = await MigrationHost.ReadHistoryAsync(database.ConnectionString);
        history.Select(row => (row.Module, row.Version, row.Name)).Should().Equal(
            ("alpha", 1, "create_alpha_items"),
            ("alpha", 2, "add_alpha_note"));
        history.Should().AllSatisfy(row => row.Checksum.Should().MatchRegex("^[0-9a-f]{64}$"));
        (await MigrationHost.RelationExistsAsync(database.ConnectionString, "orln.alpha_items")).Should().BeTrue();
    }

    [Fact]
    public async Task MigrateAsync_ShouldApplyOnlyRegisteredModules_WhenSubsetRegistered()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);

        // Act
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha());

        // Assert
        var history = await MigrationHost.ReadHistoryAsync(database.ConnectionString);
        history.Should().OnlyContain(row => row.Module == "alpha");
        (await MigrationHost.RelationExistsAsync(database.ConnectionString, "orln.beta_items")).Should().BeFalse();
    }

    [Fact]
    public async Task MigrateAsync_ShouldApplyOnlyNewModule_WhenModuleAddedLater()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha());
        var alphaHistory = await MigrationHost.ReadHistoryAsync(database.ConnectionString);

        // Act
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha(), TestModule.Beta());

        // Assert
        var history = await MigrationHost.ReadHistoryAsync(database.ConnectionString);
        history.Where(row => row.Module == "alpha").Should().Equal(alphaHistory);
        history.Where(row => row.Module == "beta").Select(row => row.Version).Should().Equal(1);
        (await MigrationHost.RelationExistsAsync(database.ConnectionString, "orln.beta_items")).Should().BeTrue();
    }

    [Fact]
    public async Task MigrateAsync_ShouldBeNoOp_WhenSchemaIsCurrent()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha(), TestModule.Beta());
        var historyBefore = await MigrationHost.ReadHistoryAsync(database.ConnectionString);

        // Act
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha(), TestModule.Beta());

        // Assert
        var historyAfter = await MigrationHost.ReadHistoryAsync(database.ConnectionString);
        historyAfter.Should().Equal(historyBefore);
    }

    [Fact]
    public async Task MigrateAsync_ShouldThrow_WhenAppliedScriptChecksumDiffers()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Beta());
        var editedBeta = new TestModule(
            "beta",
            new PgxMigrationScript(1, "create_beta_items", "CREATE TABLE orln.beta_items (id bigint PRIMARY KEY);"),
            new PgxMigrationScript(2, "create_beta_extra", "CREATE TABLE orln.beta_extra (id int);"));

        // Act
        var migrate = () => MigrationHost.MigrateAsync(database.ConnectionString, editedBeta);

        // Assert
        (await migrate.Should().ThrowAsync<PgxMigrationException>()).Which.Message.Should().Contain("0001_create_beta_items");
        (await MigrationHost.RelationExistsAsync(database.ConnectionString, "orln.beta_extra")).Should().BeFalse();
    }

    [Fact]
    public async Task MigrateAsync_ShouldThrow_WhenAppliedVersionMissingFromPackage()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha());
        var olderAlpha = new TestModule("alpha", TestModule.Alpha().Scripts[0]);

        // Act
        var migrate = () => MigrationHost.MigrateAsync(database.ConnectionString, olderAlpha);

        // Assert
        (await migrate.Should().ThrowAsync<PgxMigrationException>()).Which.Message.Should().Contain("0002_add_alpha_note");
    }

    [Fact]
    public async Task MigrateAsync_ShouldThrow_WhenModuleVersionsHaveGap()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        var gapped = new TestModule(
            "gapped",
            new PgxMigrationScript(1, "first", "SELECT 1;"),
            new PgxMigrationScript(3, "third", "SELECT 3;"));

        // Act
        var migrate = () => MigrationHost.MigrateAsync(database.ConnectionString, gapped);

        // Assert
        await migrate.Should().ThrowAsync<PgxMigrationException>();
        (await MigrationHost.SchemaExistsAsync(database.ConnectionString, PgxOrleansDefaults.Schema)).Should().BeFalse();
    }

    [Fact]
    public async Task MigrateAsync_ShouldRollBackScriptAndHistoryRow_WhenScriptFails()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        var failing = new TestModule(
            "failing",
            new PgxMigrationScript(1, "create_failing_items", "CREATE TABLE orln.failing_items (id int);"),
            new PgxMigrationScript(2, "fail_halfway", "CREATE TABLE orln.failing_probe (id int); SELECT 1 / 0;"));

        // Act
        var migrate = () => MigrationHost.MigrateAsync(database.ConnectionString, failing);

        // Assert
        (await migrate.Should().ThrowAsync<PgxMigrationException>())
            .WithInnerException<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.DivisionByZero);
        var history = await MigrationHost.ReadHistoryAsync(database.ConnectionString);
        history.Select(row => row.Version).Should().Equal(1);
        (await MigrationHost.RelationExistsAsync(database.ConnectionString, "orln.failing_items")).Should().BeTrue();
        (await MigrationHost.RelationExistsAsync(database.ConnectionString, "orln.failing_probe")).Should().BeFalse();
    }

    [Fact]
    public async Task MigrateAsync_ShouldSerializeRuns_WhenCalledConcurrently()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        var slow = new TestModule(
            "slow",
            new PgxMigrationScript(1, "create_slow_items", "SELECT pg_sleep(0.5); CREATE TABLE orln.slow_items (id int);"));

        // Act
        var first = MigrationHost.MigrateAsync(database.ConnectionString, slow);
        var second = MigrationHost.MigrateAsync(database.ConnectionString, slow);
        var migrateBoth = () => Task.WhenAll(first, second);

        // Assert
        await migrateBoth.Should().NotThrowAsync();
        var history = await MigrationHost.ReadHistoryAsync(database.ConnectionString);
        history.Should().ContainSingle(row => row.Module == "slow");
    }

    [Fact]
    public async Task MigrateAsync_ShouldThrow_WhenNoModulesRegistered()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);

        // Act
        var migrate = () => MigrationHost.MigrateAsync(database.ConnectionString);

        // Assert
        await migrate.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task GetPendingMigrationsAsync_ShouldReturnAllScripts_WhenHistoryTableMissing()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);

        // Act
        var pending = await MigrationHost.GetPendingAsync(database.ConnectionString, TestModule.Alpha(), TestModule.Beta());

        // Assert
        pending.Should().Equal(
            new PendingMigration("alpha", 1, "create_alpha_items"),
            new PendingMigration("alpha", 2, "add_alpha_note"),
            new PendingMigration("beta", 1, "create_beta_items"));
        (await MigrationHost.SchemaExistsAsync(database.ConnectionString, PgxOrleansDefaults.Schema)).Should().BeFalse();
    }

    [Fact]
    public async Task GetPendingMigrationsAsync_ShouldReturnNewScriptsOnly_WhenSchemaIsBehind()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await MigrationHost.MigrateAsync(database.ConnectionString, new TestModule("alpha", TestModule.Alpha().Scripts[0]));

        // Act
        var pending = await MigrationHost.GetPendingAsync(database.ConnectionString, TestModule.Alpha());

        // Assert
        pending.Should().Equal(new PendingMigration("alpha", 2, "add_alpha_note"));
    }

    [Fact]
    public async Task GetPendingMigrationsAsync_ShouldReturnEmpty_WhenSchemaIsCurrent()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha(), TestModule.Beta());

        // Act
        var pending = await MigrationHost.GetPendingAsync(database.ConnectionString, TestModule.Alpha(), TestModule.Beta());

        // Assert
        pending.Should().BeEmpty();
    }

    [Fact]
    public async Task AddModule_ShouldRegisterOnce_WhenSameModuleAddedTwice()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);

        // Act
        await using var provider = MigrationHost.Build(database.ConnectionString, TestModule.Alpha(), TestModule.Alpha());

        // Assert
        provider.GetServices<IPgxOrleansModule>().Should().ContainSingle();
    }
}
