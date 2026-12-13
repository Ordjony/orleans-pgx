using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Client.Tests;

public sealed class PgxOrleansClientRegistrationTests
{
    private const string ConnectionString = "Host=localhost;Database=orleans";

    [Fact]
    public async Task UsePgxOrleans_ShouldFailOnStart_WhenNoConnectionConfigured()
    {
        // Arrange
        using var host = TestClient.Build(client => client.UsePgxOrleans(_ => { }));

        // Act
        var start = () => host.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        (await start.Should().ThrowAsync<OptionsValidationException>())
            .Which.Message.Should().Contain(nameof(PgxOrleansOptions.ConnectionString));
    }

    [Fact]
    public void UsePgxOrleans_ShouldRegisterKeyedDataSource_WhenConnectionStringProvided()
    {
        // Arrange
        using var host = TestClient.Build(client => client.UsePgxOrleans(options => options.ConnectionString = ConnectionString));

        // Act
        var dataSource = host.Services.GetKeyedService<NpgsqlDataSource>(PgxOrleansDefaults.ServiceKey);

        // Assert
        dataSource.Should().NotBeNull();
        dataSource.ConnectionString.Should().Be(ConnectionString);
        host.Services.GetService<NpgsqlDataSource>().Should().BeNull();
    }

    [Fact]
    public void UsePgxOrleans_ShouldApplyConfigureDataSource_WhenProvided()
    {
        // Arrange
        using var host = TestClient.Build(client => client.UsePgxOrleans(options =>
        {
            options.ConnectionString = ConnectionString;
            options.ConfigureDataSource = builder => builder.ConnectionStringBuilder.ApplicationName = "pgx-tests";
        }));

        // Act
        var dataSource = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(PgxOrleansDefaults.ServiceKey);

        // Assert
        new NpgsqlConnectionStringBuilder(dataSource.ConnectionString).ApplicationName.Should().Be("pgx-tests");
    }

    [Fact]
    public void UsePgxOrleans_ShouldBindConnectionString_WhenConfigurationSectionGiven()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Orleans:Pgx:ConnectionString"] = ConnectionString })
            .Build();
        using var host = TestClient.Build(client => client.UsePgxOrleans(configuration.GetSection("Orleans:Pgx")));

        // Act
        var dataSource = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(PgxOrleansDefaults.ServiceKey);

        // Assert
        dataSource.ConnectionString.Should().Be(ConnectionString);
    }

    [Fact]
    public async Task UsePgxOrleans_ShouldUseProvidedDataSource_WhenDataSourceGiven()
    {
        // Arrange
        await using var dataSource = NpgsqlDataSource.Create(ConnectionString);
        using var host = TestClient.Build(client => client.UsePgxOrleans(dataSource));

        // Act
        var registered = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(PgxOrleansDefaults.ServiceKey);

        // Assert
        registered.Should().BeSameAs(dataSource);
    }

    [Fact]
    public void UsePgxOrleans_ShouldRegisterNoModules_WhenClientConfigured()
    {
        // Arrange
        using var host = TestClient.Build(client => client.UsePgxOrleans(options => options.ConnectionString = ConnectionString));

        // Act
        var modules = host.Services.GetServices<IPgxOrleansModule>();

        // Assert
        modules.Should().BeEmpty();
    }

    [Fact]
    public void AddPgxOrleansDataSource_ShouldThrow_WhenCalledTwice()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddPgxOrleansDataSource(options => options.ConnectionString = ConnectionString);

        // Act
        var addAgain = () => services.AddPgxOrleansDataSource(options => options.ConnectionString = ConnectionString);

        // Assert
        addAgain.Should().Throw<InvalidOperationException>();
    }
}
