using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Settings of one named PostgreSQL grain storage provider.
/// </summary>
public sealed class PgxGrainStorageOptions
{
    /// <summary>
    /// Serializer for the grain state stored as <c>jsonb</c>.
    /// </summary>
    [Required]
    public JsonSerializerOptions SerializerOptions { get; set; } = CreateDefaultSerializerOptions();

    /// <summary>
    /// Creates the serializer options a provider uses unless configured otherwise.
    /// </summary>
    public static JsonSerializerOptions CreateDefaultSerializerOptions() =>
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
}

[OptionsValidator]
internal sealed partial class PgxGrainStorageOptionsValidator : IValidateOptions<PgxGrainStorageOptions>;
