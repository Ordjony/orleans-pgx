using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Orleans;
using Orleans.Runtime;
using Ordjony.Orleans.Pgx.Reminders;
using Ordjony.Orleans.Pgx.TestSupport;

namespace Ordjony.Orleans.Pgx.Reminders.Tests;

internal sealed class RemindersDatabase : IAsyncDisposable
{
    public static readonly DateTime BaseTime = new(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);

    private readonly PostgresDatabase database;

    private RemindersDatabase(PostgresDatabase database)
    {
        this.database = database;
        DataSource = database.CreateDataSource();
        Table = new PgxReminderTable(DataSource);
    }

    public string ConnectionString => database.ConnectionString;

    public NpgsqlDataSource DataSource { get; }

    public PgxReminderTable Table { get; }

    public static async Task<RemindersDatabase> CreateAsync(PostgresFixture fixture)
    {
        var database = await fixture.CreateDatabaseAsync(TestContext.Current.CancellationToken);

        var services = new ServiceCollection();
        services.AddPgxOrleans(options => options.ConnectionString = database.ConnectionString).AddReminders();
        await using (var provider = services.BuildServiceProvider())
        {
            await provider.MigratePgxOrleansAsync(TestContext.Current.CancellationToken);
        }

        return new RemindersDatabase(database);
    }

    public static ReminderEntry CreateEntry(GrainId grainId, string name = "tick") => new()
    {
        GrainId = grainId,
        ReminderName = name,
        StartAt = BaseTime,
        Period = TimeSpan.FromMinutes(5)
    };

    public static GrainId CreateGrainId(int key) => GrainId.Create("test-grain", key.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public async ValueTask DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await database.DisposeAsync();
    }
}
