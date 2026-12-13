using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Ordjony.Orleans.Pgx.Server.Tests;

public sealed class PgxOrleansRegistrationTests
{
    private const string ConnectionString = "Host=localhost;Database=orleans";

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
    public void UsePgxOrleans_ShouldRegisterKeyedDataSourceAndMigrator_WhenConnectionStringProvided()
    {
        // Arrange
        using var host = TestSilo.Build(silo => silo.UsePgxOrleans(options => options.ConnectionString = ConnectionString));

        // Act
        var dataSource = host.Services.GetKeyedService<NpgsqlDataSource>(PgxOrleansDefaults.ServiceKey);

        // Assert
        dataSource.Should().NotBeNull();
        dataSource.ConnectionString.Should().Be(ConnectionString);
        host.Services.GetService<NpgsqlDataSource>().Should().BeNull();
        host.Services.GetService<IPgxOrleansMigrator>().Should().NotBeNull();
    }

    [Fact]
    public async Task AddPgxOrleans_ShouldUseProvidedDataSource_WhenDataSourceGiven()
    {
        // Arrange
        await using var dataSource = NpgsqlDataSource.Create(ConnectionString);
        var services = new ServiceCollection();
        services.AddPgxOrleans(dataSource);
        await using var provider = services.BuildServiceProvider();

        // Act
        var registered = provider.GetRequiredKeyedService<NpgsqlDataSource>(PgxOrleansDefaults.ServiceKey);

        // Assert
        registered.Should().BeSameAs(dataSource);
        provider.GetService<IPgxOrleansMigrator>().Should().NotBeNull();
    }
}
