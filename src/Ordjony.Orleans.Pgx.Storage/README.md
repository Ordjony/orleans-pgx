# Ordjony.Orleans.Pgx.Storage

PostgreSQL grain storage for Microsoft Orleans. Grain state is serialized with System.Text.Json and stored as `jsonb`.

```csharp
// Silo
silo.UsePgxOrleans(o => o.ConnectionString = connectionString)
    .AddGrainStorageAsDefault()
    .AddGrainStorage("PubSubStore", o => o.SerializerOptions = mySerializerOptions);

// Migration host
services.AddPgxOrleans(o => o.ConnectionString = connectionString).AddGrainStorage();
```

See the [repository README](https://github.com/Ordjony/orleans-pgx#readme) for migrations, configuration and the rules for grain state types.
