using Module.Application.Common;
using Module.Application.Contracts.Permissions;
using Module.Application.Contracts.Profile;
using Module.Application.Contracts.Roles;
using Module.Application.Contracts.Uploads;
using Module.Application.Contracts.Users;
using Module.Domain.Entities;
using System.Text.Json;

namespace Module.Application.Mappings;

public static class EntityMappings
{
    public static PermissionDto ToDto(this Permission p) => new(p.Id, p.Name, p.Title);

    public static RoleDetail ToDetail(this Role r) =>
        new(r.Id, r.Name, r.Level, r.Active,
            r.Permissions.OrderBy(p => p.Name).Select(p => p.ToDto()).ToList(),
            r.CreatedAt, r.UpdatedAt, r.DeletedAt);

    public static UserDetail ToDetail(this User u) =>
        new(u.Id, u.Username, u.Name, u.Surname, u.Email, u.Blocked, u.Role.ToDetail(),
            u.Photo?.ToResponse(), u.CreatedAt, u.UpdatedAt, u.DeletedAt);

    public static ProfileResponse ToProfileResponse(this User u) =>
        new(u.Id, u.Username, u.Name, u.Surname, u.Email, u.Blocked, u.Role.ToDetail(),
            u.Photo?.ToResponse(), u.CreatedAt, u.UpdatedAt, u.DeletedAt);

    public static UploadResponse ToResponse(this Upload u) =>
        new(u.Id, u.Url, u.SecureUrl, u.ResourceType, u.Format, u.OriginalFilename, u.Width, u.Height, u.Bytes,
            FromJson<List<string>>(u.Tags), FromJson<List<EagerVariant>>(u.Eager), u.CreatedAt,
            u.Blurhash, UploadRules.BuildPlaceholderUrl(u.SecureUrl, u.ResourceType));

    private static T? FromJson<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<T>(json); }
        catch (JsonException) { return null; }
    }
}
