using Microsoft.Extensions.DependencyInjection;
using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Client.Tests;

public sealed class PgxOrleansModuleRegistrationTests
{
    [Fact]
    public void AddModule_ShouldRegisterOnce_WhenSameModuleAddedTwice()
    {
        // Arrange
        var builder = new TestBuilder(new ServiceCollection());

        // Act
        builder.AddModule(new TestModule("alpha")).AddModule(new TestModule("alpha"));

        // Assert
        builder.Services.BuildServiceProvider().GetServices<IPgxOrleansModule>().Should().ContainSingle();
    }

    [Fact]
    public void AddModule_ShouldKeepRegistrationOrder_WhenModulesAdded()
    {
        // Arrange
        var builder = new TestBuilder(new ServiceCollection());

        // Act
        builder.AddModule(new TestModule("beta")).AddModule(new TestModule("alpha"));

        // Assert
        builder.Services.BuildServiceProvider().GetServices<IPgxOrleansModule>()
            .Select(module => module.Name).Should().Equal("beta", "alpha");
    }

    private sealed class TestBuilder(IServiceCollection services) : IPgxOrleansBuilder
    {
        public IServiceCollection Services { get; } = services;
    }

    private sealed class TestModule(string name) : IPgxOrleansModule
    {
        public string Name { get; } = name;

        public IReadOnlyList<PgxMigrationScript> Scripts { get; } = [];
    }
}
