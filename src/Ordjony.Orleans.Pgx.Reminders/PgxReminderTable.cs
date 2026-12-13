using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Orleans;
using Orleans.Runtime;

namespace Ordjony.Orleans.Pgx.Reminders;

internal sealed class PgxReminderTable(
    [FromKeyedServices(PgxOrleansDefaults.ServiceKey)] NpgsqlDataSource dataSource) : IReminderTable
{
    public Task<ReminderTableData> ReadRows(GrainId grainId) => ReadRows(grainId, CancellationToken.None);

    public async Task<ReminderTableData> ReadRows(GrainId grainId, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(RemindersSql.ReadByGrain);
        command.Parameters.AddWithValue("grain_id", grainId.ToString());
        return new ReminderTableData(await ReadEntriesAsync(command, cancellationToken));
    }

    public Task<ReminderTableData> ReadRows(uint begin, uint end) => ReadRows(begin, end, CancellationToken.None);

    public async Task<ReminderTableData> ReadRows(uint begin, uint end, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(begin < end ? RemindersSql.ReadInRange : RemindersSql.ReadOutsideRange);
        command.Parameters.AddWithValue("begin", (long)begin);
        command.Parameters.AddWithValue("end", (long)end);
        return new ReminderTableData(await ReadEntriesAsync(command, cancellationToken));
    }

    public Task<ReminderEntry?> ReadRow(GrainId grainId, string reminderName) => ReadRow(grainId, reminderName, CancellationToken.None);

    public async Task<ReminderEntry?> ReadRow(GrainId grainId, string reminderName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reminderName);

        await using var command = dataSource.CreateCommand(RemindersSql.ReadOne);
        command.Parameters.AddWithValue("grain_id", grainId.ToString());
        command.Parameters.AddWithValue("reminder_name", reminderName);
        return (await ReadEntriesAsync(command, cancellationToken)).SingleOrDefault();
    }

    public Task<string?> UpsertRow(ReminderEntry entry) => UpsertRow(entry, CancellationToken.None);

    public async Task<string?> UpsertRow(ReminderEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var etag = Guid.NewGuid().ToString("N");
        await using var command = dataSource.CreateCommand(RemindersSql.Upsert);
        command.Parameters.AddWithValue("grain_id", entry.GrainId.ToString());
        command.Parameters.AddWithValue("reminder_name", entry.ReminderName);
        command.Parameters.AddWithValue("grain_hash", (long)entry.GrainId.GetUniformHashCode());
        command.Parameters.AddWithValue("start_at", ToUtc(entry.StartAt));
        command.Parameters.AddWithValue("period", entry.Period);
        command.Parameters.AddWithValue("etag", etag);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return etag;
    }

    public Task<bool> RemoveRow(GrainId grainId, string reminderName, string eTag) => RemoveRow(grainId, reminderName, eTag, CancellationToken.None);

    public async Task<bool> RemoveRow(GrainId grainId, string reminderName, string eTag, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reminderName);
        if (eTag is null)
        {
            return false;
        }

        await using var command = dataSource.CreateCommand(RemindersSql.Remove);
        command.Parameters.AddWithValue("grain_id", grainId.ToString());
        command.Parameters.AddWithValue("reminder_name", reminderName);
        command.Parameters.AddWithValue("etag", eTag);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public Task TestOnlyClearTable() => TestOnlyClearTable(CancellationToken.None);

    public async Task TestOnlyClearTable(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(RemindersSql.RemoveAll);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<List<ReminderEntry>> ReadEntriesAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        var entries = new List<ReminderEntry>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            entries.Add(new ReminderEntry
            {
                GrainId = GrainId.Parse(reader.GetString(0), CultureInfo.InvariantCulture),
                ReminderName = reader.GetString(1),
                StartAt = reader.GetDateTime(2),
                Period = reader.GetTimeSpan(3),
                ETag = reader.GetString(4)
            });
        }

        return entries;
    }

    /// <summary>
    /// Converts to the UTC kind, the only one Npgsql accepts for <c>timestamptz</c>.
    /// </summary>
    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
