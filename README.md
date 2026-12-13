# Ordjony.Orleans.Pgx

PostgreSQL providers for [Microsoft Orleans](https://github.com/dotnet/orleans): clustering, grain storage and reminders, built directly on [Npgsql](https://www.npgsql.org/) with hand-written SQL.

| Package | Use it in | Contents |
|---|---|---|
| `Ordjony.Orleans.Pgx.Client` | clients, silos, migration host | Connection options, keyed `NpgsqlDataSource`, builder interfaces, client entry point |
| `Ordjony.Orleans.Pgx.Server` | silos, migration host | Silo and migration-host entry points, migration runner, silo schema check |
| `Ordjony.Orleans.Pgx.Clustering` | clients, silos, migration host | `IMembershipTable` for silos, `IGatewayListProvider` for clients |
| `Ordjony.Orleans.Pgx.Reminders` | silos, migration host | `IReminderTable` |
| `Ordjony.Orleans.Pgx.Storage` | silos, migration host | `IGrainStorage`, default and named providers |

Target framework: `net11.0`. Built on Orleans 10.4 and Npgsql 11; tested against PostgreSQL 19.

Clustering is the only module a client uses. A client references `Ordjony.Orleans.Pgx.Clustering` (which brings `Client`) and never loads the Orleans silo runtime.

## How schema is managed

Each module ships its own SQL migration scripts. All tables live in the `orln` schema, and applied migrations are recorded in `orln.schema_migrations`, keyed by module and version.

**Migrations never run on their own.** Run them from a separate, single-instance migration host before the Orleans hosts start, for example a Kubernetes pre-deploy job:

```csharp
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddPgxOrleans(o => o.ConnectionString = builder.Configuration.GetConnectionString("Orleans"))
    .AddClustering()
    .AddReminders()
    .AddGrainStorage();

using var host = builder.Build();
await host.Services.MigratePgxOrleansAsync();
```

- The runner takes a PostgreSQL advisory lock, so two migration hosts started by mistake run one after the other.
- Each script runs in its own transaction together with its history row.
- Migrations are forward-only. A changed script that was already applied, or an applied version missing from the package (a downgrade), fails the run before anything executes.
- Only the modules you register are migrated; adding a module later migrates just that module.

## Silo

```csharp
builder.UseOrleans(silo =>
{
    silo.UsePgxOrleans(o => o.ConnectionString = connectionString)
        .AddClustering()
        .AddReminders()
        .AddGrainStorageAsDefault()
        .AddGrainStorage("PubSubStore")
        .ValidateSchemaOnStartup();
});
```

`ValidateSchemaOnStartup()` is opt-in. It fails silo startup before the silo joins the cluster when the silo's modules have migrations the database lacks, with a `PgxSchemaNotMigratedException` listing them. It never applies migrations.

## Client

```csharp
builder.UseOrleansClient(client =>
{
    client.UsePgxOrleans(o => o.ConnectionString = connectionString)
        .AddClustering();
});
```

## Connection

Every module shares one keyed `NpgsqlDataSource` (key `PgxOrleansDefaults.ServiceKey`), so it never clashes with an `NpgsqlDataSource` your application registers itself. Configure it in one of three ways:

- `UsePgxOrleans(o => o.ConnectionString = ...)`, optionally with `o.ConfigureDataSource = b => ...` to adjust the `NpgsqlDataSourceBuilder`;
- `UsePgxOrleans(configuration.GetSection("Orleans:Pgx"))`, binding `ConnectionString`;
- `UsePgxOrleans(dataSource)`, passing a ready `NpgsqlDataSource` (Aspire, Entra ID authentication and similar). You keep ownership of it.

## Clustering

Membership rows are keyed by `ClusterOptions.ClusterId`, so blue/green clusters can share one database. Writes check the table version and the row etag in one transaction. The provider passes the [Orleans Clustering TestKit](https://www.nuget.org/packages/Microsoft.Orleans.Clustering.TestKit) conformance suite.

## Reminders

Reminders are not keyed by cluster or service: the database belongs to one service. During a blue/green overlap both clusters read the same reminders and fire them, as with Orleans' ADO.NET provider.

## Grain storage

Grain state is serialized with System.Text.Json and stored as `jsonb` in `orln.grain_state`, so it is readable and queryable in SQL. All named providers share the table; the provider name selects serializer options:

```csharp
silo.UsePgxOrleans(...)
    .AddGrainStorage("PubSubStore", o => o.SerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web));
```

The default serializer options are `JsonSerializerDefaults.Web` with `JsonStringEnumConverter`. Options are made read-only when the provider is created.

### Rules for state types

- State types need public settable properties or a constructor System.Text.Json can bind. `[GenerateSerializer]` and `[Id]` have no effect.
- State types need a public parameterless constructor: missing and cleared state is reset to a new instance, as with Orleans' own providers.
- Renaming a property loses its stored value. Keep the old name with `[JsonPropertyName]`.
- Polymorphic state needs `[JsonPolymorphic]` and `[JsonDerivedType]` on the base type. `jsonb` reorders object keys, so the provider turns on `AllowOutOfOrderMetadataProperties`; serializer options you made read-only yourself must set it.
- `jsonb` rejects `\u0000`. Encode state holding arbitrary strings or binary data, for example as Base64 `byte[]`.
- Hot state types can use a source-generated `JsonSerializerContext` through `SerializerOptions.TypeInfoResolverChain`.
- Keep state small: large `jsonb` values are TOASTed and every write rewrites the whole value.

A payload that can't be deserialized is logged and rethrown; it is never replaced by a default state.

## Contributing

```
dotnet build
dotnet test
```

The tests start PostgreSQL with [Testcontainers](https://dotnet.testcontainers.org/), so they need Docker or Podman. Podman on Windows works without configuration through its Docker-compatible `docker_engine` pipe.

## License

[MIT](LICENSE)
