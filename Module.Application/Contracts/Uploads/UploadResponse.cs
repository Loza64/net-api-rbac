namespace Module.Application.Contracts.Uploads;

public record UploadResponse(
    long Id,
    string Url,
    string SecureUrl,
    string ResourceType,
    string? Format,
    string? OriginalFilename,
    int? Width,
    int? Height,
    long? Bytes,
    IReadOnlyList<string>? Tags,
    IReadOnlyList<EagerVariant>? Eager,
    DateTime CreatedAt,
    string? Blurhash,
    string? PlaceholderUrl);
