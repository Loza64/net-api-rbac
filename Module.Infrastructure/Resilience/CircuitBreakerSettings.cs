using System.ComponentModel.DataAnnotations;

namespace Module.Infrastructure.Resilience;

public class CircuitBreakerSettings
{
    public const string SectionName = "CircuitBreaker";

    [Range(10, 300_000)] public int TimeoutMs { get; set; } = 8000;

    [Range(10, 600_000)] public int UploadTimeoutMs { get; set; } = 90_000;

    [Range(1, 100)] public int ErrorThresholdPercentage { get; set; } = 50;

    [Range(500, 3_600_000)] public int ResetTimeoutMs { get; set; } = 15000;

    [Range(2, 10_000)] public int VolumeThreshold { get; set; } = 5;

    [Range(500, 3_600_000)] public int SamplingDurationMs { get; set; } = 10000;
}
