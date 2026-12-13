namespace Ordjony.Orleans.Pgx.Clustering;

internal static class ClusteringSql
{
    public const string VersionTable = $"{PgxOrleansDefaults.Schema}.membership_version";

    public const string MembershipTable = $"{PgxOrleansDefaults.Schema}.membership";

    private const string SiloKey = "address = @address AND port = @port AND generation = @generation";

    private const string MemberColumns =
        "m.address, m.port, m.generation, m.silo_name, m.host_name, m.role_name, m.status, m.proxy_port, "
        + "m.update_zone, m.fault_zone, m.suspect_times, m.start_time, m.i_am_alive_time, m.etag";

    public const string InsertVersion =
        $"INSERT INTO {VersionTable} (cluster_id, version) VALUES (@cluster_id, 0) ON CONFLICT (cluster_id) DO NOTHING";

    public const string ReadAll = $"""
        SELECT v.version, {MemberColumns}
        FROM {VersionTable} v
        LEFT JOIN {MembershipTable} m ON m.cluster_id = v.cluster_id
        WHERE v.cluster_id = @cluster_id
        """;

    public const string ReadRow = $"""
        SELECT v.version, {MemberColumns}
        FROM {VersionTable} v
        LEFT JOIN {MembershipTable} m ON m.cluster_id = v.cluster_id
            AND m.address = @address AND m.port = @port AND m.generation = @generation
        WHERE v.cluster_id = @cluster_id
        """;

    public const string BumpVersion =
        $"UPDATE {VersionTable} SET version = @version WHERE cluster_id = @cluster_id AND version = @expected_version";

    public const string InsertMember = $"""
        INSERT INTO {MembershipTable} (
            cluster_id, address, port, generation, silo_name, host_name, role_name, status, proxy_port,
            update_zone, fault_zone, suspect_times, start_time, i_am_alive_time, etag)
        VALUES (
            @cluster_id, @address, @port, @generation, @silo_name, @host_name, @role_name, @status, @proxy_port,
            @update_zone, @fault_zone, @suspect_times, @start_time, @i_am_alive_time, @etag)
        ON CONFLICT (cluster_id, address, port, generation) DO NOTHING
        """;

    public const string UpdateMember = $"""
        UPDATE {MembershipTable}
        SET silo_name = @silo_name, host_name = @host_name, role_name = @role_name, status = @status, proxy_port = @proxy_port,
            update_zone = @update_zone, fault_zone = @fault_zone, suspect_times = @suspect_times, start_time = @start_time,
            i_am_alive_time = @i_am_alive_time, etag = @etag
        WHERE cluster_id = @cluster_id AND {SiloKey} AND etag = @expected_etag
        """;

    public const string UpdateIAmAlive =
        $"UPDATE {MembershipTable} SET i_am_alive_time = @i_am_alive_time WHERE cluster_id = @cluster_id AND {SiloKey}";

    // Orleans' MembershipEntry.EffectiveUpdateTime: the latest of start time, heartbeat and any suspicion vote.
    public const string DeleteDefunctMembers = $"""
        DELETE FROM {MembershipTable} m
        WHERE m.cluster_id = @cluster_id AND m.status = @dead
          AND GREATEST(
                m.start_time,
                m.i_am_alive_time,
                (SELECT max((vote ->> 'at')::timestamptz) FROM jsonb_array_elements(m.suspect_times) AS vote)) < @before
        """;

    public const string DeleteClusterMembers = $"DELETE FROM {MembershipTable} WHERE cluster_id = @cluster_id";

    public const string DeleteClusterVersion = $"DELETE FROM {VersionTable} WHERE cluster_id = @cluster_id";

    public const string ReadGateways =
        $"SELECT address, proxy_port, generation FROM {MembershipTable} WHERE cluster_id = @cluster_id AND status = @active AND proxy_port > 0";
}
