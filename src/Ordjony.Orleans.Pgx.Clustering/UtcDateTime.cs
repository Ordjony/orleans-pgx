namespace Ordjony.Orleans.Pgx.Clustering;

internal static class UtcDateTime
{
    /// <summary>
    /// Converts to the UTC kind, the only one Npgsql accepts for <c>timestamptz</c>.
    /// </summary>
    public static DateTime From(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
