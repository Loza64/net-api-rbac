using Microsoft.AspNetCore.Authorization;
using Module.Application.Abstractions;

namespace Module.Api.Authorization;

public sealed class ActiveUserHandler(IPermissionService permissions) : AuthorizationHandler<ActiveUserRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ActiveUserRequirement requirement)
    {
        var userId = context.User.GetUserIdOrNull();
        if (userId is null) return;

        if (await permissions.IsActiveAsync(userId.Value))
            context.Succeed(requirement);
    }
}
