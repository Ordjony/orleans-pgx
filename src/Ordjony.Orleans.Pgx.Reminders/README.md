# Ordjony.Orleans.Pgx.Reminders

PostgreSQL reminder table for Microsoft Orleans.

```csharp
// Silo
silo.UsePgxOrleans(o => o.ConnectionString = connectionString).AddReminders();

// Migration host
services.AddPgxOrleans(o => o.ConnectionString = connectionString).AddReminders();
```

See the [repository README](https://github.com/Ordjony/orleans-pgx#readme) for migrations, configuration and the rules for grain state types.
