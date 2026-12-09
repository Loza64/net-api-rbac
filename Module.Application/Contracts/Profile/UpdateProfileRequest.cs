using Module.Application.Contracts.Common;

namespace Module.Application.Contracts.Profile;

public record UpdateProfileRequest(
    string? Username = null, string? Name = null, string? Surname = null, string? Email = null,
    IdRequest? Photo = null);
