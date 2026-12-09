using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Application.Common;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Uploads;
using Module.Application.Mappings;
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

public class UploadService(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IMediaStorage storage,
    IUploadUsage usage,
    IImagePlaceholderGenerator placeholders) : IUploadService
{
    public async Task<UploadResponse> UploadAsync(
        FileUpload file, IEnumerable<string>? tags, long? uploadedById, CancellationToken ct)
    {
        EnsureValid([file]);
        return (await StoreAsync(file, UploadRules.NormalizeTags(tags), uploadedById, ct)).ToResponse();
    }

    public async Task<IReadOnlyList<UploadResponse>> UploadManyAsync(
        IReadOnlyList<FileUpload> files, IEnumerable<string>? tags, long? uploadedById, CancellationToken ct)
    {
        EnsureValid(files);
        if (files.Count > UploadRules.MaxFilesPerRequest)
            throw AppException.BadRequest($"Se permiten como máximo {UploadRules.MaxFilesPerRequest} archivos por solicitud.");

        var normalizedTags = UploadRules.NormalizeTags(tags);
        var uploads = new List<UploadResponse>(files.Count);
        foreach (var file in files)
            uploads.Add((await StoreAsync(file, normalizedTags, uploadedById, ct)).ToResponse());
        return uploads;
    }

    public async Task<PagedResult<UploadResponse>> ListAsync(UploadListQuery q, CancellationToken ct)
    {
        var page = await db.Uploads.AsNoTracking()
            .OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id)
            .ToPagedAsync(q.Page, q.PageSize, ct);
        return new PagedResult<UploadResponse>(page.Data.Select(u => u.ToResponse()).ToList(), page.Pagination);
    }

    public async Task<UploadResponse> GetAsync(long id, CancellationToken ct)
    {
        var upload = await db.Uploads.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct)
                     ?? throw NotFound(id);
        return upload.ToResponse();
    }

    public async Task<UploadResponse> DeleteAsync(long id, CancellationToken ct)
    {
        var upload = await db.Uploads.FirstOrDefaultAsync(u => u.Id == id, ct)
                     ?? throw NotFound(id);

        if ((await usage.FindInUseAsync([id], ct)).Count > 0)
            throw AppException.Conflict(
                "El archivo está en uso. Quítalo de las entidades que lo usan antes de eliminarlo.");

        await storage.DeleteAsync(upload.PublicId, upload.ResourceType, ct);

        db.Uploads.Remove(upload);
        await unitOfWork.SaveChangesAsync(ct);

        return upload.ToResponse();
    }

    public async Task<Upload> GetForAttachAsync(long id, UploadAttachOptions options, CancellationToken ct)
    {
        var upload = await db.Uploads.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw NotFound(id);

        if (options.OwnerId is { } ownerId && upload.UploadedById != ownerId)
            throw AppException.Forbidden("Solo puedes usar archivos que hayas subido tú.");

        if (options.ResourceTypes is { Count: > 0 } types
            && !types.Contains(upload.ResourceType, StringComparer.OrdinalIgnoreCase))
            throw AppException.BadRequest($"El archivo debe ser de tipo: {string.Join(", ", types)}.");

        return upload;
    }

    public async Task<IReadOnlyList<long>> FindOrphanIdsAsync(DateTime olderThanUtc, CancellationToken ct)
    {
        var candidates = await db.Uploads.AsNoTracking()
            .Where(u => u.CreatedAt < olderThanUtc)
            .OrderBy(u => u.Id)
            .Select(u => u.Id)
            .ToListAsync(ct);
        if (candidates.Count == 0) return [];

        var inUse = await usage.FindInUseAsync(candidates, ct);
        return candidates.Where(id => !inUse.Contains(id)).ToList();
    }

    private async Task<Upload> StoreAsync(
        FileUpload file, IReadOnlyList<string> tags, long? uploadedById, CancellationToken ct)
    {
        var blurhash = ComputeBlurhash(file);
        var stored = await storage.UploadAsync(file, tags, ct);

        var upload = new Upload
        {
            UploadedById = uploadedById,
            PublicId = stored.PublicId,
            Url = stored.Url,
            SecureUrl = stored.SecureUrl,
            ResourceType = stored.ResourceType,
            Format = stored.Format,
            OriginalFilename = file.FileName,
            Width = stored.Width,
            Height = stored.Height,
            Bytes = stored.Bytes,
            Phash = stored.Phash,
            Blurhash = blurhash,
            Placeholder = stored.Placeholder,
            Tags = stored.Tags is null ? null : JsonSerializer.Serialize(stored.Tags),
            Eager = stored.Eager is null ? null : JsonSerializer.Serialize(stored.Eager),
            Colors = stored.ColorsJson,
            Faces = stored.FacesJson,
            Predominant = stored.PredominantJson
        };

        db.Uploads.Add(upload);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch
        {
            db.Uploads.Remove(upload);
            try { await storage.DeleteAsync(stored.PublicId, stored.ResourceType, CancellationToken.None); }
            catch { }
            throw;
        }

        return upload;
    }

    private string? ComputeBlurhash(FileUpload file)
    {
        if (!file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || !file.Content.CanSeek)
            return null;

        file.Content.Position = 0;
        var blurhash = placeholders.ComputeBlurhash(file.Content);
        file.Content.Position = 0;
        return blurhash;
    }

    private static void EnsureValid(IReadOnlyList<FileUpload> files)
    {
        if (files.Count == 0 || files.Any(f => f.Length == 0))
            throw AppException.BadRequest("No se recibió ningún archivo.");

        var invalid = files.FirstOrDefault(f => !UploadRules.AllowedMimeTypes.Contains(f.ContentType));
        if (invalid is not null)
            throw AppException.BadRequest(
                $"Tipo de archivo no permitido: {invalid.FileName}. Solo se aceptan imágenes, videos y PDF.");
    }

    private static AppException NotFound(long id) => AppException.NotFound($"No existe el archivo con id {id}.");
}
