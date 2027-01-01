namespace Module.Infrastructure.Resilience;

public sealed record PollyCircuitSnapshot(string Pipeline, string State, bool Enabled);
