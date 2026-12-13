using Orleans;
using Orleans.Runtime;

namespace Ordjony.Orleans.Pgx.EndToEnd.Tests.Grains;

public interface ICounterGrain : IGrainWithStringKey
{
    Task<int> IncrementAsync();

    Task<int> GetAsync();

    Task<string> GetActivationIdAsync();

    Task<SiloAddress> GetSiloAsync();

    Task DeactivateAsync();
}

public sealed class CounterState
{
    public int Count { get; set; }
}

public sealed class CounterGrain(
    [PersistentState("counter")] IPersistentState<CounterState> counter,
    ILocalSiloDetails siloDetails) : Grain, ICounterGrain
{
    private readonly string activationId = Guid.NewGuid().ToString("N");

    public async Task<int> IncrementAsync()
    {
        counter.State.Count++;
        await counter.WriteStateAsync();
        return counter.State.Count;
    }

    public Task<int> GetAsync() => Task.FromResult(counter.State.Count);

    public Task<string> GetActivationIdAsync() => Task.FromResult(activationId);

    public Task<SiloAddress> GetSiloAsync() => Task.FromResult(siloDetails.SiloAddress);

    public Task DeactivateAsync()
    {
        DeactivateOnIdle();
        return Task.CompletedTask;
    }
}
