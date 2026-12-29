using Microsoft.AspNetCore.Authorization;
using Module.Application.Abstractions;

namespace Module.Api.Authorization;

public sealed class PermissionHandler(IPermissionService permissions) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var userId = context.User.GetUserIdOrNull();
        if (userId is null) return;

        var granted = await permissions.GetPermissionsAsync(userId.Value);
        if (granted.Contains(requirement.Permission))
            context.Succeed(requirement);
    }
}
