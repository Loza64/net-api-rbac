using Module.Api.Authorization;
using Module.Application.Abstractions;

namespace Module.Api.Auth;

public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public long? UserId => accessor.HttpContext?.User.GetUserIdOrNull();
}
