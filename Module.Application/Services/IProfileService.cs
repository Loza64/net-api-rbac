using Module.Application.Contracts.Common;
using Module.Application.Contracts.Profile;

namespace Module.Application.Services;

public interface IProfileService
{
    Task<ProfileResponse> GetAsync(long userId, CancellationToken ct);
    Task<ProfileResponse> UpdateAsync(long userId, UpdateProfileRequest request, CancellationToken ct);
    Task<ProfileResponse> UpdatePhotoAsync(long userId, IdRequest request, CancellationToken ct);
    Task<ProfileResponse> RemovePhotoAsync(long userId, CancellationToken ct);
    Task ChangePasswordAsync(long userId, ChangePasswordRequest request, CancellationToken ct);
}
