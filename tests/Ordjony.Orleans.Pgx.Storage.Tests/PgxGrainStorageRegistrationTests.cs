using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Orleans.Hosting;
using Orleans.Storage;
using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Storage.Tests;

public sealed class PgxGrainStorageRegistrationTests
{
    private const string ConnectionString = "Host=localhost;Database=orleans";

    [Fact]
    public void AddGrainStorageAsDefault_ShouldRegisterDefaultAndKeyedStorage_WhenSiloConfigured()
    {
        // Arrange
        using var host = BuildSilo(silo => silo.AddGrainStorageAsDefault());

        // Act
        var defaultStorage = host.Services.GetRequiredService<IGrainStorage>();

        // Assert
        defaultStorage.Should().BeOfType<PgxGrainStorage>();
        defaultStorage.Should().BeSameAs(host.Services.GetRequiredKeyedService<IGrainStorage>("Default"));
    }

    [Fact]
    public void AddGrainStorage_ShouldRegisterModuleOnce_WhenSeveralProvidersAdded()
    {
        // Arrange
        using var host = BuildSilo(silo => silo.AddGrainStorageAsDefault().AddGrainStorage("PubSubStore"));

        // Act
        var modules = host.Services.GetServices<IPgxOrleansModule>();

        // Assert
        modules.Select(module => module.Name).Should().Equal("storage");
        host.Services.GetRequiredKeyedService<IGrainStorage>("PubSubStore").Should().BeOfType<PgxGrainStorage>();
    }

    [Fact]
    public void AddGrainStorage_ShouldFreezeSerializerOptions_WhenProviderCreated()
    {
        // Arrange
        var serializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        using var host = BuildSilo(silo => silo.AddGrainStorage("Frozen", options => options.SerializerOptions = serializerOptions));

        // Act
        host.Services.GetRequiredKeyedService<IGrainStorage>("Frozen");

        // Assert
        serializerOptions.IsReadOnly.Should().BeTrue();
        serializerOptions.AllowOutOfOrderMetadataProperties.Should().BeTrue();
    }

    [Fact]
    public async Task AddGrainStorage_ShouldFailOnStart_WhenSerializerOptionsMissing()
    {
        // Arrange
        using var host = BuildSilo(silo => silo.AddGrainStorage("Broken", options => options.SerializerOptions = null!), withClustering: true);

        // Act
        var start = () => host.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        (await start.Should().ThrowAsync<OptionsValidationException>())
            .Which.Message.Should().Contain(nameof(PgxGrainStorageOptions.SerializerOptions));
    }

    [Fact]
    public void AddGrainStorage_ShouldRegisterModuleOnly_WhenMigrationHostConfigured()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddPgxOrleans(options => options.ConnectionString = ConnectionString).AddGrainStorage();

        // Assert
        using var provider = services.BuildServiceProvider();
        provider.GetServices<IPgxOrleansModule>().Select(module => module.Name).Should().Equal("storage");
        provider.GetService<IGrainStorage>().Should().BeNull();
    }

    [Fact]
    public void Scripts_ShouldHaveContiguousVersions_WhenEmbedded()
    {
        // Act
        var versions = StorageModule.Instance.Scripts.Select(script => script.Version).ToList();

        // Assert
        versions.Should().NotBeEmpty().And.Equal(Enumerable.Range(1, versions.Count));
    }

    private static IHost BuildSilo(Action<IPgxSiloBuilder> configure, bool withClustering = false)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.UseOrleans(silo =>
        {
            if (withClustering)
            {
                silo.UseLocalhostClustering();
            }

            configure(silo.UsePgxOrleans(options => options.ConnectionString = ConnectionString));
        });
        return builder.Build();
    }
}
