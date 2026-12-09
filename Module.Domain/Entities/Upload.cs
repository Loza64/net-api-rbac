using Module.Domain.Common;

namespace Module.Domain.Entities;

public class Upload : BaseEntity
{
    public string PublicId { get; set; } = default!;
    public string Url { get; set; } = default!;
    public string SecureUrl { get; set; } = default!;
    public string ResourceType { get; set; } = default!;
    public string? Format { get; set; }
    public string? OriginalFilename { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public long? Bytes { get; set; }
    public string? Phash { get; set; }
    public bool Placeholder { get; set; }
    public string? Blurhash { get; set; }

    public string? Tags { get; set; }

    public string? Eager { get; set; }

    public string? Colors { get; set; }
    public string? Faces { get; set; }
    public string? Predominant { get; set; }

    public long? UploadedById { get; set; }
    public User? UploadedBy { get; set; }
}
