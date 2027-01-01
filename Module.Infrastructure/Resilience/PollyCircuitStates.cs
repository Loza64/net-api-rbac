using Polly.CircuitBreaker;
using System.Collections.Concurrent;

namespace Module.Infrastructure.Resilience;

public sealed class PollyCircuitStates
{
    private readonly ConcurrentDictionary<string, CircuitBreakerStateProvider> _states = new();

    public CircuitBreakerStateProvider Track(string pipeline)
    {
        var state = new CircuitBreakerStateProvider();
        if (!_states.TryAdd(pipeline, state))
            throw new InvalidOperationException($"El pipeline de Polly '{pipeline}' ya tiene un circuit breaker registrado.");
        return state;
    }

    public IReadOnlyList<PollyCircuitSnapshot> GetStatus() =>
        _states
            .OrderBy(entry => entry.Key)
            .Select(entry => new PollyCircuitSnapshot(
                entry.Key,
                StateName(entry.Value.CircuitState),
                entry.Value.CircuitState != CircuitState.Isolated))
            .ToList();

    private static string StateName(CircuitState state) => state switch
    {
        CircuitState.Open or CircuitState.Isolated => "open",
        CircuitState.HalfOpen => "halfOpen",
        _ => "closed"
    };
}
