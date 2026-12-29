using Module.Application.Contracts.Common;
using Module.Application.Contracts.Roles;

namespace Module.Application.Services;

public interface IRoleService
{
    Task<PagedResult<RoleDetail>> ListAsync(RoleListQuery query, CancellationToken ct);
    Task<RoleDetail> GetAsync(long id, CancellationToken ct);
    Task<RoleDetail> CreateAsync(CreateRoleRequest request, long currentUserId, CancellationToken ct);
    Task<RoleDetail> UpdateAsync(long id, UpdateRoleRequest request, long currentUserId, CancellationToken ct);
    Task DeleteAsync(long id, long currentUserId, CancellationToken ct);
    Task RestoreAsync(long id, long currentUserId, CancellationToken ct);
    Task<RoleDetail> SetPermissionsAsync(long id, SetRolePermissionsRequest request, long currentUserId, CancellationToken ct);
}
