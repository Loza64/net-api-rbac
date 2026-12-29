namespace Module.Infrastructure.Resilience;

public sealed record CircuitBreakerStats(
    long Fires, long Successes, long Failures, long Rejects, long Timeouts, double LatencyMeanMs);
