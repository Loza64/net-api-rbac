namespace Module.Infrastructure.Resilience;

public sealed record CircuitBreakerSnapshot(string Name, string State, bool Enabled, CircuitBreakerStats Stats);
