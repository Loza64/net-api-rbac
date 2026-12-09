using System.Net;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;
using Module.Application.Abstractions;
using Module.Application.Common;
using Module.Application.Contracts.Uploads;
using Module.Infrastructure.Resilience;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Module.Infrastructure.Media;

public sealed class CloudinaryMediaStorage : IMediaStorage
{
    public const string UploadBreaker = "cloudinary.upload";
    public const string DestroyBreaker = "cloudinary.destroy";

    private readonly CloudinarySettings _settings;
    private readonly Cloudinary? _cloudinary;
    private readonly ResilientCircuit _uploadCircuit;
    private readonly ResilientCircuit _destroyCircuit;

    public CloudinaryMediaStorage(
        IOptions<CloudinarySettings> options,
        IOptions<CircuitBreakerSettings> breakerOptions,
        CircuitBreakerRegistry breakers)
    {
        _settings = options.Value;
        if (_settings.IsConfigured)
        {
            _cloudinary = new Cloudinary(new Account(_settings.CloudName, _settings.ApiKey, _settings.ApiSecret));
            _cloudinary.Api.Secure = true;
        }

        _uploadCircuit = breakers.Get(UploadBreaker, breakerOptions.Value.UploadTimeoutMs);
        _destroyCircuit = breakers.Get(DestroyBreaker);
    }

    public Task<StoredMedia> UploadAsync(FileUpload file, IReadOnlyList<string> tags, CancellationToken ct)
    {
        var cloudinary = GetClient();
        return _uploadCircuit.ExecuteAsync(async token =>
        {
            if (file.Content.CanSeek) file.Content.Position = 0;
            var description = new FileDescription(file.FileName, file.Content);
            var tagList = string.Join(',', tags);

            BaseResult result = ResolveResourceType(file.ContentType) switch
            {
                ResourceType.Video => await cloudinary.UploadAsync(new VideoUploadParams
                {
                    File = description,
                    Folder = _settings.Folder,
                    Tags = tagList,
                    UseFilename = true,
                    UniqueFilename = true,
                    Overwrite = false
                }, cancellationToken: token),
                ResourceType.Raw => await cloudinary.UploadAsync(new RawUploadParams
                {
                    File = description,
                    Folder = _settings.Folder,
                    Tags = tagList,
                    UseFilename = true,
                    UniqueFilename = true,
                    Overwrite = false
                }, cancellationToken: token),
                _ => await cloudinary.UploadAsync(new ImageUploadParams
                {
                    File = description,
                    Folder = _settings.Folder,
                    Tags = tagList,
                    UseFilename = true,
                    UniqueFilename = true,
                    Overwrite = false,
                    Phash = true,
                    Colors = true,
                    Faces = true,
                    EagerTransforms = [new Transformation().Width(400).Height(400).Crop("fill").Gravity("auto")]
                }, cancellationToken: token),
            };

            EnsureSuccess(result, "subir el archivo");
            return ToStoredMedia(result.JsonObj);
        }, ct);
    }

    public Task DeleteAsync(string publicId, string resourceType, CancellationToken ct)
    {
        var cloudinary = GetClient();
        return _destroyCircuit.ExecuteAsync(async token =>
        {
            var result = await cloudinary.DestroyAsync(new DeletionParams(publicId)
            {
                ResourceType = ParseResourceType(resourceType),
                Invalidate = true
            });
            if (result.Error is not null && result.StatusCode != HttpStatusCode.NotFound)
                EnsureSuccess(result, "eliminar el archivo");
            return true;
        }, ct);
    }

    private Cloudinary GetClient() =>
        _cloudinary ?? throw new AppException(503, "Servicio no disponible",
            "Cloudinary no está configurado. Define Cloudinary__CloudName, Cloudinary__ApiKey y Cloudinary__ApiSecret.");

    private static ResourceType ResolveResourceType(string contentType) =>
        contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ? ResourceType.Video
        : string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase) ? ResourceType.Raw
        : ResourceType.Image;

    private static ResourceType ParseResourceType(string resourceType) => resourceType.ToLowerInvariant() switch
    {
        "video" => ResourceType.Video,
        "raw" => ResourceType.Raw,
        _ => ResourceType.Image
    };

    private static void EnsureSuccess(BaseResult result, string action)
    {
        if (result.Error is null) return;

        var status = (int)result.StatusCode;
        var message = $"Cloudinary no pudo {action}: {result.Error.Message}";
        if (status is >= 400 and < 500)
            throw AppException.BadRequest(message);
        throw new CloudinaryServiceException(message);
    }

    private static StoredMedia ToStoredMedia(JToken? json)
    {
        if (json is null) throw new CloudinaryServiceException("Cloudinary devolvió una respuesta vacía.");

        string? Str(string key) => json[key]?.Type is null or JTokenType.Null ? null : json[key]!.ToString();
        string? Raw(string key) => json[key] is { Type: not JTokenType.Null } token ? token.ToString(Formatting.None) : null;

        var eager = json["eager"] is JArray eagerArray
            ? eagerArray.Select(e => new EagerVariant(
                    e.Value<string>("url") ?? string.Empty,
                    e.Value<string>("secure_url") ?? string.Empty,
                    e.Value<int?>("width") ?? 0,
                    e.Value<int?>("height") ?? 0))
                .ToList()
            : null;

        return new StoredMedia(
            PublicId: Str("public_id") ?? throw new CloudinaryServiceException("Cloudinary no devolvió public_id."),
            Url: Str("url") ?? string.Empty,
            SecureUrl: Str("secure_url") ?? string.Empty,
            ResourceType: Str("resource_type") ?? "image",
            Format: Str("format"),
            Width: json.Value<int?>("width"),
            Height: json.Value<int?>("height"),
            Bytes: json.Value<long?>("bytes"),
            Tags: json["tags"] is JArray tags ? tags.Select(t => t.ToString()).ToList() : null,
            Placeholder: json.Value<bool?>("placeholder") ?? false,
            Phash: Str("phash"),
            ColorsJson: Raw("colors"),
            FacesJson: Raw("faces"),
            PredominantJson: Raw("predominant"),
            Eager: eager);
    }
}

public sealed class CloudinaryServiceException(string message) : Exception(message);
