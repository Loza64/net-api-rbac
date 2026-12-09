using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Module.Infrastructure.Resilience;

public sealed class CircuitBreakerRegistry(IOptions<CircuitBreakerSettings> options, ILoggerFactory loggerFactory)
{
    private readonly ConcurrentDictionary<string, ResilientCircuit> _breakers = new();

    public ResilientCircuit Get(string name, int? timeoutMs = null) =>
        _breakers.GetOrAdd(name, n => new ResilientCircuit(
            n, options.Value, TimeSpan.FromMilliseconds(timeoutMs ?? options.Value.TimeoutMs),
            loggerFactory.CreateLogger<ResilientCircuit>()));

    public IReadOnlyList<CircuitBreakerSnapshot> GetStatus() =>
        _breakers.Values.OrderBy(b => b.Name).Select(b => b.GetSnapshot()).ToList();
}
