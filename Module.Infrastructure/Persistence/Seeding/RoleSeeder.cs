using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Domain.Constants;
using Module.Domain.Entities;

namespace Module.Infrastructure.Persistence.Seeding;

internal static class RoleSeeder
{
    private static readonly Dictionary<string, string[]> DefaultPermissions = new()
    {
        [RoleNames.User] = [PermissionNames.UploadsCreate],
    };

    public static async Task SeedAsync(IApplicationDbContext db, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        foreach (var name in RoleNames.Base)
        {
            var level = RoleLevels.Fixed[name];
            var existing = await db.Roles.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Name == name, ct);
            if (existing is not null)
            {
                existing.Level = level;
                continue;
            }

            var defaults = DefaultPermissions.GetValueOrDefault(name, []);
            List<Permission> permissions = defaults.Length == 0
                ? []
                : await db.Permissions.Where(p => defaults.Contains(p.Name)).ToListAsync(ct);
            db.Roles.Add(new Role { Name = name, Level = level, Permissions = permissions });
        }
        await unitOfWork.SaveChangesAsync(ct);
    }
}
