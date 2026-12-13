namespace Ordjony.Orleans.Pgx;

/// <summary>
/// The database schema and the migrations shipped in the packages disagree, or a migration failed.
/// </summary>
public class PgxMigrationException : Exception
{
    public PgxMigrationException()
    {
    }

    public PgxMigrationException(string message)
        : base(message)
    {
    }

    public PgxMigrationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
