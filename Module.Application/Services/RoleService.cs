using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Application.Common;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Roles;
using Module.Application.Mappings;
using Module.Domain.Constants;
using Module.Domain.Entities;

namespace Module.Application.Services;

public class RoleService(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IPermissionService permissions,
    IActorProvider actors) : IRoleService
{
    public async Task<PagedResult<RoleDetail>> ListAsync(RoleListQuery q, CancellationToken ct)
    {
        var query = db.Roles.AsNoTracking();
        if (q.Deleted)
            query = query.IgnoreQueryFilters().Where(r => r.DeletedAt != null);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.TrimLower();
            query = query.Where(r => r.Name.ToLower().Contains(s));
        }
        if (q.Active is { } active) query = query.Where(r => r.Active == active);

        var sort = SortOrder.Parse(q.Sort, "id");
        IOrderedQueryable<Role> ordered = sort.By.ToLowerInvariant() switch
        {
            "name" => sort.Descending ? query.OrderByDescending(r => r.Name) : query.OrderBy(r => r.Name),
            "level" => sort.Descending ? query.OrderByDescending(r => r.Level) : query.OrderBy(r => r.Level),
            _ => sort.Descending ? query.OrderByDescending(r => r.Id) : query.OrderBy(r => r.Id),
        };

        var page = await ordered.ThenBy(r => r.Id).Include(r => r.Permissions).ToPagedAsync(q.Page, q.PageSize, ct);
        return new PagedResult<RoleDetail>(page.Data.Select(r => r.ToDetail()).ToList(), page.Pagination);
    }

    public async Task<RoleDetail> GetAsync(long id, CancellationToken ct)
    {
        var role = await db.Roles.AsNoTracking().Include(r => r.Permissions)
                       .FirstOrDefaultAsync(r => r.Id == id, ct)
                   ?? throw RoleNotFound();
        return role.ToDetail();
    }

    public async Task<RoleDetail> CreateAsync(CreateRoleRequest request, long currentUserId, CancellationToken ct)
    {
        var actor = await actors.GetAsync(currentUserId, ct);
        actor.EnsureCanManageLevel(request.Level);

        var name = request.Name.Trim();
        await EnsureNameAvailableAsync(name, exceptRoleId: null, ct);

        var role = new Role { Name = name, Level = request.Level, Active = request.Active };
        await SyncPermissionsAsync(role, request.Permissions?.Select(p => p.Id) ?? [], actor, ct);
        db.Roles.Add(role);
        await unitOfWork.SaveChangesAsync(ct);
        return role.ToDetail();
    }

    public async Task<RoleDetail> UpdateAsync(long id, UpdateRoleRequest request, long currentUserId, CancellationToken ct)
    {
        var role = await LoadEditableAsync(id, ct);
        var actor = await AuthorizeAsync(role, currentUserId, ct);

        if (request.Level is { } level && level != role.Level)
            ChangeLevel(role, level, actor);

        var name = request.Name.Trim();
        if (RoleNames.Base.Contains(role.Name) && name != role.Name)
            throw AppException.Conflict($"El rol {role.Name} es un rol base y no se puede renombrar.");
        await EnsureNameAvailableAsync(name, role.Id, ct);

        role.Name = name;
        role.Active = request.Active;
        if (request.Permissions is not null)
            await SyncPermissionsAsync(role, request.Permissions.Select(p => p.Id), actor, ct);
        await unitOfWork.SaveChangesAsync(ct);

        permissions.InvalidateAll();
        return role.ToDetail();
    }

    public async Task DeleteAsync(long id, long currentUserId, CancellationToken ct)
    {
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw RoleNotFound();
        EnsureNotProtected(role);
        if (RoleNames.Base.Contains(role.Name))
            throw AppException.Conflict($"El rol {role.Name} es un rol base y no se puede eliminar.");
        await AuthorizeAsync(role, currentUserId, ct);

        if (await db.Users.AnyAsync(u => u.RoleId == id, ct))
            throw AppException.Conflict("No se puede eliminar un rol que tiene usuarios asignados.");

        role.DeletedAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);
        permissions.InvalidateAll();
    }

    public async Task RestoreAsync(long id, long currentUserId, CancellationToken ct)
    {
        var role = await db.Roles.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw RoleNotFound();
        if (role.DeletedAt is null)
            return;
        await AuthorizeAsync(role, currentUserId, ct);

        if (await db.Roles.AnyAsync(r => r.Id != id && r.Name == role.Name, ct))
            throw AppException.Conflict("Ya existe un rol activo con ese nombre.");

        role.DeletedAt = null;
        await unitOfWork.SaveChangesAsync(ct);
        permissions.InvalidateAll();
    }

    public async Task<RoleDetail> SetPermissionsAsync(
        long id, SetRolePermissionsRequest request, long currentUserId, CancellationToken ct)
    {
        var role = await LoadEditableAsync(id, ct);
        var actor = await AuthorizeAsync(role, currentUserId, ct);

        await SyncPermissionsAsync(role, request.PermissionIds, actor, ct);
        await unitOfWork.SaveChangesAsync(ct);

        permissions.InvalidateAll();
        return role.ToDetail();
    }

    private async Task<Role> LoadEditableAsync(long id, CancellationToken ct)
    {
        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == id, ct)
                   ?? throw RoleNotFound();
        EnsureNotProtected(role);
        return role;
    }

    private async Task<Actor> AuthorizeAsync(Role role, long currentUserId, CancellationToken ct)
    {
        var actor = await actors.GetAsync(currentUserId, ct);
        actor.EnsureCanManageLevel(role.Level);
        return actor;
    }

    private static void ChangeLevel(Role role, int level, Actor actor)
    {
        if (RoleLevels.Fixed.ContainsKey(role.Name))
            throw AppException.Conflict($"El rol {role.Name} es un rol base y su nivel es fijo.");
        actor.EnsureCanManageLevel(level);
        role.Level = level;
    }

    private async Task EnsureNameAvailableAsync(string name, long? exceptRoleId, CancellationToken ct)
    {
        if (string.Equals(name, RoleNames.SuperAdmin, StringComparison.OrdinalIgnoreCase))
            throw AppException.Conflict("El nombre SuperAdmin está reservado.");

        var others = exceptRoleId is { } id ? db.Roles.Where(r => r.Id != id) : db.Roles;
        if (await others.AnyAsync(r => r.Name == name, ct))
            throw AppException.Conflict("Ya existe un rol con ese nombre.");
    }

    private async Task SyncPermissionsAsync(Role role, IEnumerable<long> permissionIds, Actor actor, CancellationToken ct)
    {
        var wanted = permissionIds.ToHashSet();
        var all = await db.Permissions.Where(permission => wanted.Contains(permission.Id)).ToListAsync(ct);
        var missing = wanted.Except(all.Select(permission => permission.Id)).ToList();
        if (missing.Count > 0)
            throw AppException.NotFound($"Permisos inexistentes: {string.Join(", ", missing)}");

        var added = all.Where(permission => role.Permissions.All(existing => existing.Id != permission.Id)).ToList();
        actor.EnsureCanGrant(added.Select(permission => permission.Name));

        role.Permissions.RemoveAll(permission => !wanted.Contains(permission.Id));
        foreach (var permission in added)
            role.Permissions.Add(permission);
    }

    private static void EnsureNotProtected(Role role)
    {
        if (role.Name == RoleNames.SuperAdmin)
            throw AppException.Conflict("El rol SuperAdmin está protegido: siempre tiene todos los permisos y no se puede modificar.");
    }

    private static AppException RoleNotFound() => AppException.NotFound("Rol no encontrado.");
}
