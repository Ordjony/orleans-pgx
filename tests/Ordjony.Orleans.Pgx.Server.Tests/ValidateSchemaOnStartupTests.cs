using Npgsql;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Server.Tests;

public sealed class ValidateSchemaOnStartupTests(PostgresFixture fixture)
{
    [Fact]
    public async Task ValidateSchemaOnStartup_ShouldFailSiloStart_WhenMigrationsPending()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await MigrationHost.MigrateAsync(database.ConnectionString, new TestModule("alpha", TestModule.Alpha().Scripts[0]));
        using var host = TestSilo.Build(silo => silo
            .UsePgxOrleans(options => options.ConnectionString = database.ConnectionString)
            .AddModule(TestModule.Alpha())
            .ValidateSchemaOnStartup());

        // Act
        var start = () => host.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        var exception = await start.Should().ThrowAsync<Exception>();
        FindInChain<PgxSchemaNotMigratedException>(exception.Which)
            .Should().ContainSingle()
            .Which.PendingMigrations.Should().Equal(new PendingMigration("alpha", 2, "add_alpha_note"));
    }

    [Fact]
    public async Task ValidateSchemaOnStartup_ShouldFailSiloStart_WhenAppliedScriptChecksumDiffers()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha());
        await TamperChecksumAsync(database.ConnectionString, "alpha", 1);
        using var host = TestSilo.Build(silo => silo
            .UsePgxOrleans(options => options.ConnectionString = database.ConnectionString)
            .AddModule(TestModule.Alpha())
            .ValidateSchemaOnStartup());

        // Act
        var start = () => host.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        var exception = await start.Should().ThrowAsync<Exception>();
        FindInChain<PgxMigrationException>(exception.Which).Should().ContainSingle()
            .Which.Message.Should().Contain("0001_create_alpha_items");
    }

    [Fact]
    public async Task ValidateSchemaOnStartup_ShouldStartSilo_WhenSchemaIsCurrent()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha());
        using var host = TestSilo.Build(silo => silo
            .UsePgxOrleans(options => options.ConnectionString = database.ConnectionString)
            .AddModule(TestModule.Alpha())
            .ValidateSchemaOnStartup());

        // Act
        var start = () => host.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        await start.Should().NotThrowAsync();
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ValidateSchemaOnStartup_ShouldIgnoreUnregisteredModules_WhenTheirMigrationsArePending()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await MigrationHost.MigrateAsync(database.ConnectionString, TestModule.Alpha());
        (await MigrationHost.GetPendingAsync(database.ConnectionString, TestModule.Beta())).Should().NotBeEmpty();
        using var host = TestSilo.Build(silo => silo
            .UsePgxOrleans(options => options.ConnectionString = database.ConnectionString)
            .AddModule(TestModule.Alpha())
            .ValidateSchemaOnStartup());

        // Act
        var start = () => host.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        await start.Should().NotThrowAsync();
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    private static List<TException> FindInChain<TException>(Exception exception)
        where TException : Exception
    {
        var found = new List<TException>();
        var pending = new Stack<Exception>([exception]);
        while (pending.TryPop(out var current))
        {
            if (current is TException match)
            {
                found.Add(match);
                continue;
            }

            if (current is AggregateException aggregate)
            {
                aggregate.InnerExceptions.ToList().ForEach(pending.Push);
            }
            else if (current.InnerException is not null)
            {
                pending.Push(current.InnerException);
            }
        }

        return found;
    }

    private static async Task TamperChecksumAsync(string connectionString, string module, int version)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "UPDATE orln.schema_migrations SET checksum = repeat('0', 64) WHERE module = @module AND version = @version",
            connection);
        command.Parameters.AddWithValue("module", module);
        command.Parameters.AddWithValue("version", version);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
