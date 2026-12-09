using System.Collections.Concurrent;
using Module.Application.Abstractions;
using Module.Application.Contracts.Uploads;

namespace Module.Test.Support;

public sealed class FakeMediaStorage : IMediaStorage
{
    public ConcurrentBag<string> DeletedPublicIds { get; } = [];

    public Task<StoredMedia> UploadAsync(FileUpload file, IReadOnlyList<string> tags, CancellationToken ct)
    {
        var publicId = $"test/{Guid.NewGuid():N}";
        var resourceType = file.ContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ? "video"
            : file.ContentType == "application/pdf" ? "raw" : "image";
        var url = $"http://res.cloudinary.com/test/{resourceType}/upload/v1/{publicId}";

        return Task.FromResult(new StoredMedia(
            publicId, url, url.Replace("http://", "https://"), resourceType, "png",
            100, 100, file.Length, tags, false, null, null, null, null,
            [new EagerVariant(url, url, 400, 400)]));
    }

    public Task DeleteAsync(string publicId, string resourceType, CancellationToken ct)
    {
        DeletedPublicIds.Add(publicId);
        return Task.CompletedTask;
    }
}
