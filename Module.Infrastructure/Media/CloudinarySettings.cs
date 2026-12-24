using System.ComponentModel.DataAnnotations;

namespace Module.Infrastructure.Media;

public class CloudinarySettings
{
    public const string SectionName = "Cloudinary";

    [Required] public string CloudName { get; set; } = default!;
    [Required] public string ApiKey { get; set; } = default!;
    [Required] public string ApiSecret { get; set; } = default!;
    [Required] public string Folder { get; set; } = default!;
}
