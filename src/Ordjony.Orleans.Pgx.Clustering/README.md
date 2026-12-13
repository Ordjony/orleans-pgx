# Ordjony.Orleans.Pgx.Clustering

PostgreSQL clustering for Microsoft Orleans: a membership table for silos and a gateway list provider for clients. Membership is keyed by `ClusterOptions.ClusterId`, so blue/green clusters can share one database.

```csharp
// Silo (also reference Ordjony.Orleans.Pgx.Server)
silo.UsePgxOrleans(o => o.ConnectionString = connectionString).AddClustering();

// Client
client.UsePgxOrleans(o => o.ConnectionString = connectionString).AddClustering();

// Migration host (also reference Ordjony.Orleans.Pgx.Server)
services.AddPgxOrleans(o => o.ConnectionString = connectionString).AddClustering();
```

See the [repository README](https://github.com/Ordjony/orleans-pgx#readme) for migrations, configuration and the rules for grain state types.
