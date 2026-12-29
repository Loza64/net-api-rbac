using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Module.Api.Authorization;
using Module.Api.Infrastructure;
using Module.Application.Common;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Uploads;
using Module.Application.Services;
using Module.Domain.Constants;

namespace Module.Api.Controllers;

[ApiController]
[Route("api/uploads")]
public class UploadsController(IUploadService uploads) : ControllerBase
{
    private const long MaxRequestBytes = 100L * 1024 * 1024;

    [HttpPost, HasPermission(PermissionNames.UploadsCreate), EnableRateLimiting(RateLimitPolicies.Uploads)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<ActionResult<UploadResponse>> Upload(
        IFormFile? file, [FromForm] List<string>? tags, CancellationToken ct)
    {
        if (file is null)
            throw AppException.BadRequest("No se recibió ningún archivo.");

        await using var stream = file.OpenReadStream();
        var created = await uploads.UploadAsync(ToFileUpload(file, stream), tags, User.GetUserId(), ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPost("many"), HasPermission(PermissionNames.UploadsCreate), EnableRateLimiting(RateLimitPolicies.Uploads)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<ActionResult<IReadOnlyList<UploadResponse>>> UploadMany(
        List<IFormFile>? files, [FromForm] List<string>? tags, CancellationToken ct)
    {
        var streams = new List<Stream>();
        try
        {
            var fileUploads = (files ?? []).Select(f =>
            {
                var stream = f.OpenReadStream();
                streams.Add(stream);
                return ToFileUpload(f, stream);
            }).ToList();

            var created = await uploads.UploadManyAsync(fileUploads, tags, User.GetUserId(), ct);
            return StatusCode(StatusCodes.Status201Created, created);
        }
        finally
        {
            foreach (var stream in streams)
                await stream.DisposeAsync();
        }
    }

    [HttpGet, HasPermission(PermissionNames.UploadsRead)]
    public Task<PagedResult<UploadResponse>> List([FromQuery] UploadListQuery query, CancellationToken ct) =>
        uploads.ListAsync(query, ct);

    [HttpGet("{id:long}"), HasPermission(PermissionNames.UploadsRead)]
    public Task<UploadResponse> Get(long id, CancellationToken ct) => uploads.GetAsync(id, ct);

    [HttpDelete("{id:long}"), HasPermission(PermissionNames.UploadsDelete)]
    public Task<UploadResponse> Delete(long id, CancellationToken ct) => uploads.DeleteAsync(id, ct);

    private static FileUpload ToFileUpload(IFormFile file, Stream stream) =>
        new(stream, Path.GetFileName(file.FileName), file.ContentType ?? string.Empty, file.Length);
}
