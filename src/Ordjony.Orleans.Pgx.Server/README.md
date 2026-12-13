# Ordjony.Orleans.Pgx.Server

Silo and migration-host registration for the Ordjony.Orleans.Pgx PostgreSQL providers for Microsoft Orleans: the schema migration runner and the opt-in silo schema check.

Migration host:

```csharp
builder.Services.AddPgxOrleans(o => o.ConnectionString = connectionString)
    .AddClustering()
    .AddReminders()
    .AddGrainStorage();

using var host = builder.Build();
await host.Services.MigratePgxOrleansAsync();
```

Silo:

```csharp
builder.UseOrleans(silo =>
{
    silo.UsePgxOrleans(o => o.ConnectionString = connectionString)
        .AddClustering()
        .ValidateSchemaOnStartup();
});
```

See the [repository README](https://github.com/Ordjony/orleans-pgx#readme) for migrations, configuration and the rules for grain state types.
