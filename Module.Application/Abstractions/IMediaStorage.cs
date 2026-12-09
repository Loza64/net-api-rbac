using Module.Application.Contracts.Uploads;

namespace Module.Application.Abstractions;

public interface IMediaStorage
{
    Task<StoredMedia> UploadAsync(FileUpload file, IReadOnlyList<string> tags, CancellationToken ct);
    Task DeleteAsync(string publicId, string resourceType, CancellationToken ct);
}
