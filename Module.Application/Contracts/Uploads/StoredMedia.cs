namespace Module.Application.Contracts.Uploads;

public sealed record StoredMedia(
    string PublicId,
    string Url,
    string SecureUrl,
    string ResourceType,
    string? Format,
    int? Width,
    int? Height,
    long? Bytes,
    IReadOnlyList<string>? Tags,
    bool Placeholder,
    string? Phash,
    string? ColorsJson,
    string? FacesJson,
    string? PredominantJson,
    IReadOnlyList<EagerVariant>? Eager);
