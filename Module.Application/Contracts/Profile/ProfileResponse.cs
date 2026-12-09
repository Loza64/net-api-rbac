using Module.Application.Contracts.Roles;
using Module.Application.Contracts.Uploads;

namespace Module.Application.Contracts.Profile;

public record ProfileResponse(
    long Id, string Username, string Name, string Surname, string Email, bool Blocked,
    RoleDetail Role, UploadResponse? Photo, DateTime CreatedAt, DateTime UpdatedAt, DateTime? DeletedAt);
