using System.Security.Cryptography;
using System.Text;

namespace Ordjony.Orleans.Pgx.Migrations;

internal static class MigrationChecksum
{
    public static string Compute(string sql) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sql.ReplaceLineEndings("\n"))));
}
