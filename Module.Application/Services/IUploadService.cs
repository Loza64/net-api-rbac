using Module.Application.Contracts.Common;
using Module.Application.Contracts.Uploads;
using Module.Domain.Entities;

namespace Module.Application.Services;

public interface IUploadService
{
    Task<UploadResponse> UploadAsync(FileUpload file, IEnumerable<string>? tags, long? uploadedById, CancellationToken ct);
    Task<IReadOnlyList<UploadResponse>> UploadManyAsync(
        IReadOnlyList<FileUpload> files, IEnumerable<string>? tags, long? uploadedById, CancellationToken ct);
    Task<PagedResult<UploadResponse>> ListAsync(UploadListQuery query, CancellationToken ct);
    Task<UploadResponse> GetAsync(long id, CancellationToken ct);
    Task<UploadResponse> DeleteAsync(long id, CancellationToken ct);
    Task<IReadOnlyList<long>> FindOrphanIdsAsync(DateTime olderThanUtc, CancellationToken ct);

    Task<Upload> GetForAttachAsync(long id, UploadAttachOptions options, CancellationToken ct);
}
