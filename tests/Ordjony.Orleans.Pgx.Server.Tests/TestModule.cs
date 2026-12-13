using Ordjony.Orleans.Pgx.Migrations;

namespace Ordjony.Orleans.Pgx.Server.Tests;

internal sealed class TestModule(string name, IReadOnlyList<PgxMigrationScript> scripts) : IPgxOrleansModule
{
    public TestModule(string name, params PgxMigrationScript[] scripts)
        : this(name, (IReadOnlyList<PgxMigrationScript>)scripts)
    {
    }

    public string Name { get; } = name;

    public IReadOnlyList<PgxMigrationScript> Scripts { get; } = scripts;

    public static TestModule Alpha() =>
        new("alpha", PgxMigrationScripts.FromEmbeddedResources(typeof(TestModule).Assembly, "Migrations/Alpha"));

    public static TestModule Beta() =>
        new("beta", new PgxMigrationScript(1, "create_beta_items", "CREATE TABLE orln.beta_items (id int PRIMARY KEY);"));
}
