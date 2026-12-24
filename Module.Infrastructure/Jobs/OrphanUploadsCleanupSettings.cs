using System.ComponentModel.DataAnnotations;

namespace Module.Infrastructure.Jobs;

public class OrphanUploadsCleanupSettings
{
    public const string SectionName = "Jobs:OrphanUploadsCleanup";

    public bool Enabled { get; set; }

    [Required] public string Cron { get; set; } = default!;

    [Range(1, 525_600)] public int MinAgeMinutes { get; set; }
}
