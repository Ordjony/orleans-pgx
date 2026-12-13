using System.Collections.Concurrent;
using Orleans;
using Orleans.Runtime;

namespace Ordjony.Orleans.Pgx.EndToEnd.Tests.Grains;

public interface IReminderProbeGrain : IGrainWithStringKey
{
    Task StartAsync(TimeSpan period);

    Task StopAsync();
}

public sealed class ReminderProbeGrain(ILocalSiloDetails siloDetails) : Grain, IReminderProbeGrain, IRemindable
{
    public const string ReminderName = "probe";

    public async Task StartAsync(TimeSpan period) => await this.RegisterOrUpdateReminder(ReminderName, period, period);

    public async Task StopAsync()
    {
        var reminder = await this.GetReminder(ReminderName);
        if (reminder is not null)
        {
            await this.UnregisterReminder(reminder);
        }
    }

    public Task ReceiveReminder(string reminderName, TickStatus status)
    {
        ReminderTicks.Record(this.GetPrimaryKeyString(), siloDetails.SiloAddress);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Reminder ticks per grain key, shared by the in-process silos of a test cluster.
/// </summary>
public static class ReminderTicks
{
    private static readonly ConcurrentDictionary<string, ConcurrentQueue<(SiloAddress Silo, DateTime At)>> Ticks = new();

    public static void Record(string key, SiloAddress silo) => Ticks.GetOrAdd(key, _ => new()).Enqueue((silo, DateTime.UtcNow));

    public static IReadOnlyList<(SiloAddress Silo, DateTime At)> For(string key) =>
        Ticks.TryGetValue(key, out var ticks) ? [.. ticks] : [];
}
