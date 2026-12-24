using System.ComponentModel.DataAnnotations;

namespace Module.Infrastructure.Jobs;

public class RefreshTokensCleanupSettings
{
    public const string SectionName = "Jobs:RefreshTokensCleanup";

    public bool Enabled { get; set; }

    [Required] public string Cron { get; set; } = default!;
}
