namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Fixed names shared by the Ordjony.Orleans.Pgx packages.
/// </summary>
public static class PgxOrleansDefaults
{
    /// <summary>
    /// Service key of the <see cref="Npgsql.NpgsqlDataSource" /> the modules use.
    /// </summary>
    public const string ServiceKey = "Ordjony.Orleans.Pgx";

    /// <summary>
    /// Database schema that holds every table of every module.
    /// </summary>
    public const string Schema = "orln";
}
