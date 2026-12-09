using Module.Application.Contracts.Roles;
using Module.Application.Contracts.Uploads;

namespace Module.Application.Contracts.Users;

public record UserDetail(
    long Id, string Username, string Name, string Surname, string Email, bool Blocked,
    RoleDetail Role, UploadResponse? Photo, DateTime CreatedAt, DateTime UpdatedAt, DateTime? DeletedAt);
