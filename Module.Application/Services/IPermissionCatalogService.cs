using Module.Application.Contracts.Common;
using Module.Application.Contracts.Permissions;

namespace Module.Application.Services;

public interface IPermissionCatalogService
{
    Task<PagedResult<PermissionDto>> ListAsync(PermissionListQuery query, CancellationToken ct);
    Task<PermissionDto> GetAsync(long id, CancellationToken ct);
    Task<PermissionDto> UpdateAsync(long id, string title, CancellationToken ct);
}
