using Npgsql;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Server.Tests;

public sealed class PostgresFixtureTests(PostgresFixture fixture)
{
    [Fact]
    public async Task CreateDatabaseAsync_ShouldConnectToNewDatabase_WhenCreated()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabaseAsync(cancellationToken);
        await using var dataSource = database.CreateDataSource();
        await using var command = dataSource.CreateCommand("SELECT current_database()");

        // Act
        var currentDatabase = await command.ExecuteScalarAsync(cancellationToken);

        // Assert
        currentDatabase.Should().Be(database.Name);
    }

    [Fact]
    public async Task DisposeAsync_ShouldDropDatabase_WhenDisposed()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabaseAsync(cancellationToken);

        // Act
        await database.DisposeAsync();

        // Assert
        await using var connection = new NpgsqlConnection(fixture.AdminConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT count(*) FROM pg_database WHERE datname = @name", connection);
        command.Parameters.AddWithValue("name", database.Name);
        var count = await command.ExecuteScalarAsync(cancellationToken);
        count.Should().Be(0L);
    }
}
