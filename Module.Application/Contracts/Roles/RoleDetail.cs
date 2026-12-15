using Module.Application.Contracts.Permissions;

namespace Module.Application.Contracts.Roles;

public record RoleDetail(
    long Id, string Name, int Level, bool Active, IReadOnlyList<PermissionDto> Permissions,
    DateTime CreatedAt, DateTime UpdatedAt, DateTime? DeletedAt);
