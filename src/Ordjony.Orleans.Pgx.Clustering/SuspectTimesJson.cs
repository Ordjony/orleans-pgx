using System.Text.Json;
using System.Text.Json.Serialization;
using Orleans.Runtime;

namespace Ordjony.Orleans.Pgx.Clustering;

internal static partial class SuspectTimesJson
{
    public static string? Serialize(List<Tuple<SiloAddress, DateTime>>? suspectTimes) =>
        suspectTimes is null
            ? null
            : JsonSerializer.Serialize(
                suspectTimes.Select(suspect => new SuspectTime(suspect.Item1.ToParsableString(), UtcDateTime.From(suspect.Item2))).ToList(),
                SuspectTimesJsonContext.Default.ListSuspectTime);

    public static List<Tuple<SiloAddress, DateTime>> Deserialize(string json) =>
        JsonSerializer.Deserialize(json, SuspectTimesJsonContext.Default.ListSuspectTime)!
            .Select(suspect => Tuple.Create(SiloAddress.FromParsableString(suspect.Silo), suspect.At))
            .ToList();

    internal sealed record SuspectTime(string Silo, DateTime At);

    [JsonSerializable(typeof(List<SuspectTime>))]
    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
    private sealed partial class SuspectTimesJsonContext : JsonSerializerContext;
}
