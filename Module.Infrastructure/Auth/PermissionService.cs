using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;
using Module.Application.Abstractions;
using Module.Domain.Constants;

namespace Module.Infrastructure.Auth;

public class PermissionService(IApplicationDbContext db, IMemoryCache cache) : IPermissionService
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(2);
    private static CancellationTokenSource _resetToken = new();

    private sealed record UserAccess(bool Active, IReadOnlySet<string> Permissions);

    private static readonly UserAccess NoAccess = new(false, new HashSet<string>());

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(long userId, CancellationToken ct = default) =>
        (await GetAccessAsync(userId, ct)).Permissions;

    public async Task<bool> IsActiveAsync(long userId, CancellationToken ct = default) =>
        (await GetAccessAsync(userId, ct)).Active;

    private async Task<UserAccess> GetAccessAsync(long userId, CancellationToken ct)
    {
        var access = await cache.GetOrCreateAsync($"perms:{userId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Ttl;
            entry.AddExpirationToken(new CancellationChangeToken(Volatile.Read(ref _resetToken).Token));

            var roleName = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId && !u.Blocked && u.Role.Active)
                .Select(u => u.Role.Name)
                .FirstOrDefaultAsync(ct);

            if (roleName is null) return NoAccess;

            var names = roleName == RoleNames.SuperAdmin
                ? await db.Permissions.AsNoTracking().Select(p => p.Name).ToListAsync(ct)
                : await db.Users
                    .AsNoTracking()
                    .Where(u => u.Id == userId)
                    .SelectMany(u => u.Role.Permissions)
                    .Select(p => p.Name)
                    .ToListAsync(ct);

            return new UserAccess(true, names.ToHashSet());
        });

        return access ?? NoAccess;
    }

    public void InvalidateAll() =>
        Interlocked.Exchange(ref _resetToken, new CancellationTokenSource()).Cancel();
}
