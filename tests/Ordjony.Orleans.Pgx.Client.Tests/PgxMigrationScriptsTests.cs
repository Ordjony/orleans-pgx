using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Client.Tests;

public sealed class PgxMigrationScriptsTests
{
    [Fact]
    public void FromEmbeddedResources_ShouldReadVersionedScriptsInOrder_WhenFolderHasScripts()
    {
        // Act
        var scripts = PgxMigrationScripts.FromEmbeddedResources(typeof(PgxMigrationScriptsTests).Assembly, "Migrations/Sample");

        // Assert
        scripts.Select(script => (script.Version, script.Name)).Should().Equal((1, "create_sample_items"), (2, "add_sample_note"));
        scripts[0].Sql.Should().Contain("CREATE TABLE orln.sample_items");
    }

    [Fact]
    public void FromEmbeddedResources_ShouldReturnEmpty_WhenFolderHasNoScripts()
    {
        // Act
        var scripts = PgxMigrationScripts.FromEmbeddedResources(typeof(PgxMigrationScriptsTests).Assembly, "Migrations/Missing");

        // Assert
        scripts.Should().BeEmpty();
    }
}
