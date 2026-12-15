namespace Module.Application.Abstractions;

public interface IPermissionService
{
    Task<IReadOnlySet<string>> GetPermissionsAsync(long userId, CancellationToken ct = default);

    Task<bool> IsActiveAsync(long userId, CancellationToken ct = default);

    void InvalidateAll();
}
