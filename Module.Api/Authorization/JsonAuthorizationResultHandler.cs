using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Module.Api.Infrastructure;

namespace Module.Api.Authorization;

public sealed class JsonAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (!authorizeResult.Forbidden)
            return _default.HandleAsync(next, context, policy, authorizeResult);

        var failed = authorizeResult.AuthorizationFailure?.FailedRequirements.ToList() ?? [];
        var missing = failed.OfType<PermissionRequirement>().Select(r => r.Permission).ToList();

        var message = failed.OfType<ActiveUserRequirement>().Any()
            ? "Tu usuario está bloqueado o su rol está inactivo."
            : missing.Count > 0
                ? $"No tienes el permiso requerido: {string.Join(", ", missing)}."
                : ErrorResponseWriter.DefaultMessage(StatusCodes.Status403Forbidden);

        return ErrorResponseWriter.WriteAsync(context, StatusCodes.Status403Forbidden, message);
    }
}
