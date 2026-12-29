using Module.Application.Contracts.Common;
using Module.Application.Contracts.Users;

namespace Module.Application.Services;

public interface IUserService
{
    Task<PagedResult<UserDetail>> ListAsync(UserListQuery query, CancellationToken ct);
    Task<UserDetail> GetAsync(long id, CancellationToken ct);
    Task<UserDetail> CreateAsync(CreateUserRequest request, long currentUserId, CancellationToken ct);
    Task<UserDetail> UpdateAsync(long id, UpdateUserRequest request, long currentUserId, CancellationToken ct);
    Task DeleteAsync(long id, long currentUserId, CancellationToken ct);
    Task RestoreAsync(long id, long currentUserId, CancellationToken ct);
}
