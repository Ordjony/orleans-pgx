namespace Ordjony.Orleans.Pgx.Storage;

internal static class StorageSql
{
    public const string GrainStateTable = $"{PgxOrleansDefaults.Schema}.grain_state";

    private const string Key = "grain_id = @grain_id AND state_name = @state_name";

    public const string Read = $"SELECT payload, etag FROM {GrainStateTable} WHERE {Key}";

    public const string ReadETag = $"SELECT etag FROM {GrainStateTable} WHERE {Key}";

    public const string Insert = $"""
        INSERT INTO {GrainStateTable} (grain_id, state_name, grain_type, payload, etag, modified_on)
        VALUES (@grain_id, @state_name, @grain_type, @payload, @etag, now())
        ON CONFLICT (grain_id, state_name) DO NOTHING
        """;

    public const string Update =
        $"UPDATE {GrainStateTable} SET payload = @payload, etag = @etag, modified_on = now() WHERE {Key} AND etag = @expected_etag";

    public const string Delete = $"DELETE FROM {GrainStateTable} WHERE {Key} AND etag = @expected_etag";
}
