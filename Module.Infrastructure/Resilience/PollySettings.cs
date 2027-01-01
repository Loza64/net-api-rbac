using System.ComponentModel.DataAnnotations;

namespace Module.Infrastructure.Resilience;

public class PollySettings
{
    public const string SectionName = "Polly";

    [Range(0.01, 1.0)] public double CircuitBreakerFailureRatio { get; set; }

    [Range(2, 10_000)] public int CircuitBreakerMinimumThroughput { get; set; }

    [Range(500, 3_600_000)] public int CircuitBreakerSamplingDurationMs { get; set; }

    [Range(500, 3_600_000)] public int CircuitBreakerBreakDurationMs { get; set; }

    [Range(10, 600_000)] public int TimeoutUploadMs { get; set; }

    [Range(10, 300_000)] public int TimeoutDestroyMs { get; set; }

    [Range(0, 5)] public int RetryDestroyMaxAttempts { get; set; }

    [Range(0, 60_000)] public int RetryDelayMs { get; set; }
}
