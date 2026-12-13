using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Core.Tests;

public sealed class PgxOrleansRegistrationTests(PostgresFixture fixture)
{
    [Fact]
    public async Task UsePgxOrleans_ShouldFailOnStart_WhenNoConnectionConfigured()
    {
        // Arrange
        using var host = TestSilo.Build(silo => silo.UsePgxOrleans(_ => { }));

        // Act
        var start = () => host.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        (await start.Should().ThrowAsync<OptionsValidationException>())
            .Which.Message.Should().Contain(nameof(PgxOrleansOptions.ConnectionString));
    }

    [Fact]
    public async Task UsePgxOrleans_ShouldRegisterKeyedDataSource_WhenConnectionStringProvided()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        using var host = TestSilo.Build(silo => silo.UsePgxOrleans(options => options.ConnectionString = database.ConnectionString));

        // Act
        var dataSource = host.Services.GetKeyedService<NpgsqlDataSource>(PgxOrleansDefaults.ServiceKey);

        // Assert
        dataSource.Should().NotBeNull();
        new NpgsqlConnectionStringBuilder(dataSource.ConnectionString).Database.Should().Be(database.Name);
        host.Services.GetService<NpgsqlDataSource>().Should().BeNull();
    }

    [Fact]
    public async Task UsePgxOrleans_ShouldBindConnectionString_WhenConfigurationSectionGiven()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Orleans:Pgx:ConnectionString"] = database.ConnectionString })
            .Build();
        using var host = TestSilo.Build(silo => silo.UsePgxOrleans(configuration.GetSection("Orleans:Pgx")));

        // Act
        var dataSource = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(PgxOrleansDefaults.ServiceKey);

        // Assert
        new NpgsqlConnectionStringBuilder(dataSource.ConnectionString).Database.Should().Be(database.Name);
    }

    [Fact]
    public async Task AddPgxOrleans_ShouldUseProvidedDataSource_WhenDataSourceGiven()
    {
        // Arrange
        await using var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        await using var dataSource = database.CreateDataSource();
        var services = new ServiceCollection();
        services.AddPgxOrleans(dataSource);
        await using var provider = services.BuildServiceProvider();

        // Act
        var registered = provider.GetRequiredKeyedService<NpgsqlDataSource>(PgxOrleansDefaults.ServiceKey);

        // Assert
        registered.Should().BeSameAs(dataSource);
    }

    [Fact]
    public void AddPgxOrleans_ShouldThrow_WhenCalledTwice()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddPgxOrleans(options => options.ConnectionString = "Host=localhost");

        // Act
        var addAgain = () => services.AddPgxOrleans(options => options.ConnectionString = "Host=localhost");

        // Assert
        addAgain.Should().Throw<InvalidOperationException>();
    }
}
