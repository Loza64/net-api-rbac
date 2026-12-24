using System.ComponentModel.DataAnnotations;

namespace Module.Infrastructure.Resilience;

public class CircuitBreakerSettings
{
    public const string SectionName = "CircuitBreaker";

    [Range(10, 300_000)] public int TimeoutMs { get; set; }

    [Range(10, 600_000)] public int UploadTimeoutMs { get; set; }

    [Range(1, 100)] public int ErrorThresholdPercentage { get; set; }

    [Range(500, 3_600_000)] public int ResetTimeoutMs { get; set; }

    [Range(2, 10_000)] public int VolumeThreshold { get; set; }

    [Range(500, 3_600_000)] public int SamplingDurationMs { get; set; }
}
