using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Server.Tests;

public sealed class MigrationScriptsTests
{
    [Fact]
    public void Checksum_ShouldMatch_WhenLineEndingsDiffer()
    {
        // Arrange
        const string Unix = "CREATE TABLE t (\n    id int\n);\n";
        const string Windows = "CREATE TABLE t (\r\n    id int\r\n);\r\n";

        // Act
        var unixChecksum = MigrationChecksum.Compute(Unix);
        var windowsChecksum = MigrationChecksum.Compute(Windows);

        // Assert
        windowsChecksum.Should().Be(unixChecksum);
    }

    [Fact]
    public void Checksum_ShouldDiffer_WhenScriptTextDiffers()
    {
        // Act
        var original = MigrationChecksum.Compute("CREATE TABLE t (id int);");
        var edited = MigrationChecksum.Compute("CREATE TABLE t (id bigint);");

        // Assert
        edited.Should().NotBe(original);
    }

    [Fact]
    public void FromEmbeddedResources_ShouldReadScriptsInVersionOrder_WhenFolderHasScripts()
    {
        // Act
        var scripts = PgxMigrationScripts.FromEmbeddedResources(typeof(MigrationScriptsTests).Assembly, "Migrations/Alpha");

        // Assert
        scripts.Select(script => (script.Version, script.Name)).Should().Equal((1, "create_alpha_items"), (2, "add_alpha_note"));
        scripts[0].Sql.Should().Contain("CREATE TABLE orln.alpha_items");
    }

    [Fact]
    public void FromEmbeddedResources_ShouldReturnEmpty_WhenFolderHasNoScripts()
    {
        // Act
        var scripts = PgxMigrationScripts.FromEmbeddedResources(typeof(MigrationScriptsTests).Assembly, "Migrations/Missing");

        // Assert
        scripts.Should().BeEmpty();
    }
}
