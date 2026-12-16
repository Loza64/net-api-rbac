using Module.Application.Contracts.Profile;

namespace Module.Application.Contracts.Auth;

public record SessionResponse(string Token, ProfileResponse Data);
