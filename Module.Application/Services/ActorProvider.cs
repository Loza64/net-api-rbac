using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Application.Common;
using Module.Domain.Constants;

namespace Module.Application.Services;

public interface IActorProvider
{
    Task<Actor> GetAsync(long userId, CancellationToken ct);
}

public class ActorProvider(IApplicationDbContext db, IPermissionService permissions) : IActorProvider
{
    public async Task<Actor> GetAsync(long userId, CancellationToken ct)
    {
        var role = await db.Users.AsNoTracking()
                       .Where(u => u.Id == userId)
                       .Select(u => new { u.Role.Name, u.Role.Level })
                       .FirstOrDefaultAsync(ct)
                   ?? throw AppException.Unauthorized("Usuario no encontrado.");

        var level = role.Name == RoleNames.SuperAdmin ? RoleLevels.SuperAdmin : role.Level;
        return new Actor(userId, level, await permissions.GetPermissionsAsync(userId, ct));
    }
}
