using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Orleans;
using Orleans.Hosting;
using Ordjony.Orleans.Pgx.Migrations;
using Ordjony.Orleans.Pgx.Reminders;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Reminders.Tests;

public sealed class PgxRemindersRegistrationTests(PostgresFixture fixture)
{
    private const string ConnectionString = "Host=localhost;Database=orleans";

    [Fact]
    public void AddReminders_ShouldRegisterReminderTableServiceAndModule_WhenSiloConfigured()
    {
        // Arrange
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.UseOrleans(silo => silo.UsePgxOrleans(options => options.ConnectionString = ConnectionString).AddReminders());

        // Act
        using var host = builder.Build();

        // Assert
        host.Services.GetRequiredService<IReminderTable>().Should().BeOfType<PgxReminderTable>();
        host.Services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IReminderService)).Should().BeTrue();
        host.Services.GetServices<IPgxOrleansModule>().Select(module => module.Name).Should().Equal("reminders");
    }

    [Fact]
    public void AddReminders_ShouldRegisterModuleOnly_WhenMigrationHostConfigured()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddPgxOrleans(options => options.ConnectionString = ConnectionString).AddReminders().AddReminders();

        // Assert
        using var provider = services.BuildServiceProvider();
        provider.GetServices<IPgxOrleansModule>().Select(module => module.Name).Should().Equal("reminders");
        provider.GetService<IReminderTable>().Should().BeNull();
    }

    [Fact]
    public void Scripts_ShouldHaveContiguousVersions_WhenEmbedded()
    {
        // Act
        var versions = RemindersModule.Instance.Scripts.Select(script => script.Version).ToList();

        // Assert
        versions.Should().NotBeEmpty().And.Equal(Enumerable.Range(1, versions.Count));
    }

    [Fact]
    public async Task AddReminders_ShouldStartReminderService_WhenSiloStarts()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await RemindersDatabase.CreateAsync(fixture);
        var clusterId = Guid.NewGuid().ToString("N");
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.UseOrleans(silo =>
        {
            silo.UseLocalhostClustering(GetFreePort(), GetFreePort(), serviceId: clusterId, clusterId: clusterId);
            silo.UsePgxOrleans(options => options.ConnectionString = database.ConnectionString)
                .AddReminders()
                .ValidateSchemaOnStartup();
        });
        using var host = builder.Build();

        // Act
        var start = () => host.StartAsync(cancellationToken);

        // Assert
        await start.Should().NotThrowAsync();
        await host.StopAsync(cancellationToken);
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
