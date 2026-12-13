# Ordjony.Orleans.Pgx.Client

Shared connection setup and builder interfaces for the Ordjony.Orleans.Pgx PostgreSQL providers for Microsoft Orleans. It depends on `Microsoft.Orleans.Core` only, so an Orleans client never loads the silo runtime.

You normally get this package through `Ordjony.Orleans.Pgx.Clustering`.

```csharp
builder.UseOrleansClient(client =>
{
    client.UsePgxOrleans(o => o.ConnectionString = connectionString)
        .AddClustering();
});
```

See the [repository README](https://github.com/Ordjony/orleans-pgx#readme) for migrations, configuration and the rules for grain state types.
