namespace Module.Application.Common;

public static class UploadRules
{
    public const int MaxFilesPerRequest = 10;
    public const string DefaultTag = "general";

    public static readonly IReadOnlySet<string> AllowedMimeTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/pjpeg", "image/png", "image/gif", "image/webp", "image/svg+xml",
        "image/bmp", "image/x-ms-bmp", "image/tiff", "image/x-tiff", "image/heif", "image/heic",
        "image/avif", "image/vnd.microsoft.icon", "image/x-icon",
        "video/mp4", "video/mpeg", "video/quicktime", "video/webm", "video/ogg", "video/x-msvideo",
        "video/x-ms-wmv", "video/x-flv", "video/3gpp", "video/3gpp2", "video/x-matroska",
        "application/pdf",
    };

    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();

    public static bool HasValidSignature(string contentType, Stream content)
    {
        if (!string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            return true;
        if (!content.CanSeek) return false;

        var original = content.Position;
        try
        {
            content.Position = 0;
            Span<byte> header = stackalloc byte[PdfSignature.Length];
            return content.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length
                   && header.SequenceEqual(PdfSignature);
        }
        finally
        {
            content.Position = original;
        }
    }

    private const string PlaceholderTransformation = "w_40,e_blur:1000,q_auto:low,f_auto";

    public static string? BuildPlaceholderUrl(string? secureUrl, string? resourceType)
    {
        if (string.IsNullOrEmpty(secureUrl) || !string.Equals(resourceType, "image", StringComparison.OrdinalIgnoreCase))
            return null;

        const string marker = "/image/upload/";
        var index = secureUrl.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0) return null;

        var cut = index + marker.Length;
        return $"{secureUrl[..cut]}{PlaceholderTransformation}/{secureUrl[cut..]}";
    }

    public static IReadOnlyList<string> NormalizeTags(IEnumerable<string>? tags)
    {
        var parsed = (tags ?? [])
            .SelectMany(t => t.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return parsed.Count > 0 ? parsed : [DefaultTag];
    }
}
