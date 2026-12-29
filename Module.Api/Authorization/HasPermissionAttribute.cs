using Microsoft.AspNetCore.Authorization;

namespace Module.Api.Authorization;

public sealed class HasPermissionAttribute(string permission)
    : AuthorizeAttribute($"{PolicyPrefix}{permission}")
{
    public const string PolicyPrefix = "perm:";
}
