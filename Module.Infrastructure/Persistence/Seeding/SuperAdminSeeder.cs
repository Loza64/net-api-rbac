using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Application.Common;
using Module.Domain.Constants;
using Module.Domain.Entities;

namespace Module.Infrastructure.Persistence.Seeding;

internal static class SuperAdminSeeder
{
    public static async Task SeedAsync(
        IApplicationDbContext db, IUnitOfWork unitOfWork, IPasswordHasher hasher,
        SuperAdminSettings settings, CancellationToken ct)
    {
        var role = await EnsureRoleAsync(db, unitOfWork, ct);
        await EnsureUserAsync(db, unitOfWork, hasher, settings, role, ct);
    }

    private static async Task<Role> EnsureRoleAsync(
        IApplicationDbContext db, IUnitOfWork unitOfWork, CancellationToken ct)
    {
        var role = await db.Roles.Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Name == RoleNames.SuperAdmin, ct);

        if (role is null)
        {
            role = new Role { Name = RoleNames.SuperAdmin };
            db.Roles.Add(role);
        }
        role.Active = true;
        role.Level = RoleLevels.SuperAdmin;

        var granted = role.Permissions.Select(p => p.Id).ToHashSet();
        var all = await db.Permissions.ToListAsync(ct);
        foreach (var permission in all.Where(p => !granted.Contains(p.Id)))
            role.Permissions.Add(permission);

        await unitOfWork.SaveChangesAsync(ct);
        return role;
    }

    private static async Task EnsureUserAsync(
        IApplicationDbContext db, IUnitOfWork unitOfWork, IPasswordHasher hasher,
        SuperAdminSettings settings, Role role, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(u => u.RoleId == role.Id, ct))
            return;

        var email = settings.Email.TrimLower();
        var username = settings.Username.TrimLower();

        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == email, ct))
            throw new InvalidOperationException(
                $"No se pudo crear el super admin: el email '{email}' ya lo usa otro usuario. Cambia SuperAdmin__Email.");
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Username == username, ct))
            throw new InvalidOperationException(
                $"No se pudo crear el super admin: el username '{username}' ya lo usa otro usuario. Cambia SuperAdmin__Username.");

        db.Users.Add(new User
        {
            Username = username,
            Email = email,
            Password = hasher.Hash(settings.Password),
            Name = settings.Name.Trim(),
            Surname = settings.Surname.Trim(),
            RoleId = role.Id
        });
        await unitOfWork.SaveChangesAsync(ct);
    }
}
