using Microsoft.Extensions.DependencyInjection;
using Orleans;
using Orleans.Hosting;
using Ordjony.Orleans.Pgx.Reminders;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Registers PostgreSQL reminders on a silo or a migration host.
/// </summary>
public static class PgxRemindersBuilderExtensions
{
    /// <summary>
    /// Enables Orleans reminders on the silo with the PostgreSQL reminder table and the reminders schema.
    /// </summary>
    public static IPgxSiloBuilder AddReminders(this IPgxSiloBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddModule(RemindersModule.Instance);
        SiloBuilderReminderExtensions.AddReminders(builder.Services);
        builder.Services.AddSingleton<IReminderTable, PgxReminderTable>();
        return builder;
    }

    /// <summary>
    /// Registers the reminders schema for migration.
    /// </summary>
    public static IPgxMigrationBuilder AddReminders(this IPgxMigrationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddModule(RemindersModule.Instance);
    }
}
