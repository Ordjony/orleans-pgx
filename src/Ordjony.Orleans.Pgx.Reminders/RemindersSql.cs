namespace Ordjony.Orleans.Pgx.Reminders;

internal static class RemindersSql
{
    public const string RemindersTable = $"{PgxOrleansDefaults.Schema}.reminders";

    private const string Columns = "grain_id, reminder_name, start_at, period, etag";

    public const string ReadByGrain = $"SELECT {Columns} FROM {RemindersTable} WHERE grain_id = @grain_id";

    public const string ReadInRange = $"SELECT {Columns} FROM {RemindersTable} WHERE grain_hash > @begin AND grain_hash <= @end";

    public const string ReadOutsideRange = $"SELECT {Columns} FROM {RemindersTable} WHERE grain_hash > @begin OR grain_hash <= @end";

    public const string ReadOne = $"SELECT {Columns} FROM {RemindersTable} WHERE grain_id = @grain_id AND reminder_name = @reminder_name";

    public const string Upsert = $"""
        INSERT INTO {RemindersTable} (grain_id, reminder_name, grain_hash, start_at, period, etag)
        VALUES (@grain_id, @reminder_name, @grain_hash, @start_at, @period, @etag)
        ON CONFLICT (grain_id, reminder_name) DO UPDATE
        SET grain_hash = excluded.grain_hash, start_at = excluded.start_at, period = excluded.period, etag = excluded.etag
        """;

    public const string Remove = $"DELETE FROM {RemindersTable} WHERE grain_id = @grain_id AND reminder_name = @reminder_name AND etag = @etag";

    public const string RemoveAll = $"DELETE FROM {RemindersTable}";
}
