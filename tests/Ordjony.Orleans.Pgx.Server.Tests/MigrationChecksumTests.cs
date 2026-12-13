using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Server.Tests;

public sealed class MigrationChecksumTests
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
}
