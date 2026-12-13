using System.Globalization;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using Orleans;
using Orleans.Configuration;
using Orleans.Runtime;

namespace Ordjony.Orleans.Pgx.Clustering;

internal sealed class PgxMembershipTable(
    [FromKeyedServices(PgxOrleansDefaults.ServiceKey)] NpgsqlDataSource dataSource,
    IOptions<ClusterOptions> clusterOptions) : IMembershipTable
{
    private readonly string clusterId = clusterOptions.Value.ClusterId;

    public Task InitializeMembershipTable(bool tryInitTableVersion) => InitializeMembershipTableAsync(tryInitTableVersion);

    public async Task InitializeMembershipTableAsync(bool tryInitTableVersion, CancellationToken cancellationToken = default)
    {
        if (!tryInitTableVersion)
        {
            return;
        }

        await using var command = dataSource.CreateCommand(ClusteringSql.InsertVersion);
        command.Parameters.AddWithValue("cluster_id", clusterId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public Task<MembershipTableData> ReadAll() => ReadAllAsync();

    public async Task<MembershipTableData> ReadAllAsync(CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(ClusteringSql.ReadAll);
        command.Parameters.AddWithValue("cluster_id", clusterId);
        return await ReadTableDataAsync(command, cancellationToken);
    }

    public Task<MembershipTableData> ReadRow(SiloAddress key) => ReadRowAsync(key);

    public async Task<MembershipTableData> ReadRowAsync(SiloAddress key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);

        await using var command = dataSource.CreateCommand(ClusteringSql.ReadRow);
        command.Parameters.AddWithValue("cluster_id", clusterId);
        AddSiloKey(command.Parameters, key);
        return await ReadTableDataAsync(command, cancellationToken);
    }

    public Task<bool> InsertRow(MembershipEntry entry, TableVersion tableVersion) => InsertRowAsync(entry, tableVersion);

    public async Task<bool> InsertRowAsync(MembershipEntry entry, TableVersion tableVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(tableVersion);

        var insert = new NpgsqlBatchCommand(ClusteringSql.InsertMember);
        AddMemberValues(insert.Parameters, entry, NewETag());
        return await WriteWithVersionBumpAsync(tableVersion, insert, cancellationToken);
    }

    public Task<bool> UpdateRow(MembershipEntry entry, string etag, TableVersion tableVersion) => UpdateRowAsync(entry, etag, tableVersion);

    public async Task<bool> UpdateRowAsync(MembershipEntry entry, string etag, TableVersion tableVersion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(tableVersion);
        if (etag is null)
        {
            return false;
        }

        var update = new NpgsqlBatchCommand(ClusteringSql.UpdateMember);
        AddMemberValues(update.Parameters, entry, NewETag());
        update.Parameters.AddWithValue("expected_etag", etag);
        return await WriteWithVersionBumpAsync(tableVersion, update, cancellationToken);
    }

    public Task UpdateIAmAlive(MembershipEntry entry) => UpdateIAmAliveAsync(entry);

    public async Task UpdateIAmAliveAsync(MembershipEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        await using var command = dataSource.CreateCommand(ClusteringSql.UpdateIAmAlive);
        command.Parameters.AddWithValue("cluster_id", clusterId);
        AddSiloKey(command.Parameters, entry.SiloAddress);
        command.Parameters.AddWithValue("i_am_alive_time", UtcDateTime.From(entry.IAmAliveTime));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public Task CleanupDefunctSiloEntries(DateTimeOffset beforeDate) => CleanupDefunctSiloEntriesAsync(beforeDate);

    public async Task CleanupDefunctSiloEntriesAsync(DateTimeOffset beforeDate, CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(ClusteringSql.DeleteDefunctMembers);
        command.Parameters.AddWithValue("cluster_id", clusterId);
        command.Parameters.AddWithValue("dead", (int)SiloStatus.Dead);
        command.Parameters.AddWithValue("before", CeilingToMicrosecond(beforeDate.UtcDateTime));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public Task DeleteMembershipTableEntries(string clusterId) => DeleteMembershipTableEntriesAsync(clusterId);

    public async Task DeleteMembershipTableEntriesAsync(string clusterId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(clusterId);

        await using var batch = dataSource.CreateBatch();
        batch.BatchCommands.Add(new NpgsqlBatchCommand(ClusteringSql.DeleteClusterMembers) { Parameters = { new("cluster_id", clusterId) } });
        batch.BatchCommands.Add(new NpgsqlBatchCommand(ClusteringSql.DeleteClusterVersion) { Parameters = { new("cluster_id", clusterId) } });
        await batch.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<bool> WriteWithVersionBumpAsync(TableVersion tableVersion, NpgsqlBatchCommand rowWrite, CancellationToken cancellationToken)
    {
        if (!TryParseVersionETag(tableVersion.VersionEtag, out var expectedVersion))
        {
            return false;
        }

        var bumpVersion = new NpgsqlBatchCommand(ClusteringSql.BumpVersion);
        bumpVersion.Parameters.AddWithValue("cluster_id", clusterId);
        bumpVersion.Parameters.AddWithValue("version", tableVersion.Version);
        bumpVersion.Parameters.AddWithValue("expected_version", expectedVersion);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction) { BatchCommands = { bumpVersion, rowWrite } };
        await batch.ExecuteNonQueryAsync(cancellationToken);

        if (bumpVersion.RecordsAffected == 0 || rowWrite.RecordsAffected == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static async Task<MembershipTableData> ReadTableDataAsync(NpgsqlCommand command, CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new MembershipTableData(CreateTableVersion(0));
        }

        var version = reader.GetInt32(0);
        var members = new List<Tuple<MembershipEntry, string>>();
        do
        {
            if (!reader.IsDBNull(1))
            {
                members.Add(ReadMember(reader));
            }
        }
        while (await reader.ReadAsync(cancellationToken));

        return new MembershipTableData(members, CreateTableVersion(version));
    }

    private static Tuple<MembershipEntry, string> ReadMember(NpgsqlDataReader reader)
    {
        var entry = new MembershipEntry
        {
            SiloAddress = SiloAddress.New(IPAddress.Parse(reader.GetString(1)), reader.GetInt32(2), reader.GetInt32(3)),
            SiloName = reader.GetString(4),
            HostName = reader.GetString(5),
            RoleName = reader.IsDBNull(6) ? null : reader.GetString(6),
            Status = (SiloStatus)reader.GetInt32(7),
            ProxyPort = reader.GetInt32(8),
            UpdateZone = reader.GetInt32(9),
            FaultZone = reader.GetInt32(10),
            SuspectTimes = reader.IsDBNull(11) ? null : SuspectTimesJson.Deserialize(reader.GetString(11)),
            StartTime = reader.GetDateTime(12),
            IAmAliveTime = reader.GetDateTime(13)
        };

        return Tuple.Create(entry, reader.GetString(14));
    }

    private void AddMemberValues(NpgsqlParameterCollection parameters, MembershipEntry entry, string etag)
    {
        parameters.AddWithValue("cluster_id", clusterId);
        AddSiloKey(parameters, entry.SiloAddress);
        parameters.AddWithValue("silo_name", entry.SiloName);
        parameters.AddWithValue("host_name", entry.HostName);
        parameters.AddWithValue("role_name", (object?)entry.RoleName ?? DBNull.Value);
        parameters.AddWithValue("status", (int)entry.Status);
        parameters.AddWithValue("proxy_port", entry.ProxyPort);
        parameters.AddWithValue("update_zone", entry.UpdateZone);
        parameters.AddWithValue("fault_zone", entry.FaultZone);
        parameters.AddWithValue("suspect_times", NpgsqlDbType.Jsonb, (object?)SuspectTimesJson.Serialize(entry.SuspectTimes) ?? DBNull.Value);
        parameters.AddWithValue("start_time", UtcDateTime.From(entry.StartTime));
        parameters.AddWithValue("i_am_alive_time", UtcDateTime.From(entry.IAmAliveTime));
        parameters.AddWithValue("etag", etag);
    }

    private static void AddSiloKey(NpgsqlParameterCollection parameters, SiloAddress silo)
    {
        parameters.AddWithValue("address", silo.Endpoint.Address.ToString());
        parameters.AddWithValue("port", silo.Endpoint.Port);
        parameters.AddWithValue("generation", silo.Generation);
    }

    /// <summary>
    /// Rounds an exclusive cutoff up to the microsecond precision of <c>timestamptz</c>, so a row stored at a time earlier than the cutoff stays earlier.
    /// </summary>
    private static DateTime CeilingToMicrosecond(DateTime value)
    {
        var remainder = value.Ticks % TimeSpan.TicksPerMicrosecond;
        return remainder == 0 ? value : value.AddTicks(TimeSpan.TicksPerMicrosecond - remainder);
    }

    private static TableVersion CreateTableVersion(int version) => new(version, version.ToString(CultureInfo.InvariantCulture));

    private static bool TryParseVersionETag(string? etag, out int version) =>
        int.TryParse(etag, NumberStyles.None, CultureInfo.InvariantCulture, out version);

    private static string NewETag() => Guid.NewGuid().ToString("N");
}
