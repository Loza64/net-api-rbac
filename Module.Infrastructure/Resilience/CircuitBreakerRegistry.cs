using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;

namespace Module.Infrastructure.Resilience;

public sealed class CircuitBreakerRegistry(IOptions<CircuitBreakerSettings> options, ILoggerFactory loggerFactory)
{
    private readonly ConcurrentDictionary<string, ResilientCircuit> _circuits = new();

    public ResilientCircuit Add(string name, TimeSpan timeout)
    {
        var circuit = new ResilientCircuit(name, options.Value, timeout, loggerFactory.CreateLogger<ResilientCircuit>());
        if (!_circuits.TryAdd(name, circuit))
            throw new InvalidOperationException($"El circuito '{name}' ya está registrado.");
        return circuit;
    }

    public ResilientCircuit Get(string name) =>
        _circuits.TryGetValue(name, out var circuit)
            ? circuit
            : throw new InvalidOperationException($"El circuito '{name}' no está registrado; agrégalo al configurar los servicios.");

    public IReadOnlyList<CircuitBreakerSnapshot> GetStatus() =>
        _circuits.Values.OrderBy(circuit => circuit.Name).Select(circuit => circuit.GetSnapshot()).ToList();
}
