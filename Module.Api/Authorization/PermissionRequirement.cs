using Microsoft.AspNetCore.Authorization;

namespace Module.Api.Authorization;

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;
