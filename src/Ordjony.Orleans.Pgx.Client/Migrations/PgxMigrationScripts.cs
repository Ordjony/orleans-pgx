using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Ordjony.Orleans.Pgx.Migrations;

/// <summary>
/// Loads migration scripts embedded in a module assembly.
/// </summary>
public static partial class PgxMigrationScripts
{
    public const string DefaultFolder = "Migrations";

    /// <summary>
    /// Reads the scripts embedded as <c>{folder}/NNNN_name.sql</c>.
    /// </summary>
    public static IReadOnlyList<PgxMigrationScript> FromEmbeddedResources(Assembly assembly, string folder = DefaultFolder)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        var prefix = folder.Replace('\\', '/').TrimEnd('/') + "/";
        var scripts = new List<PgxMigrationScript>();

        foreach (var resourceName in assembly.GetManifestResourceNames())
        {
            var normalizedName = resourceName.Replace('\\', '/');
            if (!normalizedName.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var match = ScriptFileName().Match(normalizedName[prefix.Length..]);
            if (!match.Success)
            {
                continue;
            }

            scripts.Add(new PgxMigrationScript(
                int.Parse(match.Groups["version"].ValueSpan, CultureInfo.InvariantCulture),
                match.Groups["name"].Value,
                ReadResource(assembly, resourceName)));
        }

        return [.. scripts.OrderBy(script => script.Version)];
    }

    private static string ReadResource(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
                           ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' could not be opened.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    // Four-digit version, underscore, name; no further path segments.
    [GeneratedRegex(@"^(?<version>\d{4})_(?<name>[A-Za-z0-9_]+)\.sql$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ScriptFileName();
}
