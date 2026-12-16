using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Application.Common;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Uploads;
using Module.Application.Contracts.Users;
using Module.Application.Mappings;
using Module.Domain.Constants;
using Module.Domain.Entities;

namespace Module.Application.Services;

public interface IUserService
{
    Task<PagedResult<UserDetail>> ListAsync(UserListQuery query, CancellationToken ct);
    Task<UserDetail> GetAsync(long id, CancellationToken ct);
    Task<UserDetail> CreateAsync(CreateUserRequest request, long currentUserId, CancellationToken ct);
    Task<UserDetail> UpdateAsync(long id, UpdateUserRequest request, long currentUserId, CancellationToken ct);
    Task DeleteAsync(long id, long currentUserId, CancellationToken ct);
    Task RestoreAsync(long id, long currentUserId, CancellationToken ct);
}

public class UserService(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IPasswordHasher hasher,
    IPermissionService permissions,
    IUploadService uploads,
    IActorProvider actors) : IUserService
{
    public async Task<PagedResult<UserDetail>> ListAsync(UserListQuery q, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking();
        if (q.Deleted)
            query = query.IgnoreQueryFilters().Where(u => u.DeletedAt != null);

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLowerInvariant();
            query = query.Where(u => u.Username.ToLower().Contains(s) || u.Email.ToLower().Contains(s)
                                  || u.Name.ToLower().Contains(s) || u.Surname.ToLower().Contains(s));
        }
        if (q.Role is { } roleId) query = query.Where(u => u.RoleId == roleId);
        if (q.Blocked is { } blocked) query = query.Where(u => u.Blocked == blocked);

        var (sortBy, desc) = GetSort(q.Sort, "createdAt");
        var page = await Sort(query, sortBy, desc)
            .ThenBy(u => u.Id)
            .Include(u => u.Role).ThenInclude(r => r.Permissions)
            .Include(u => u.Photo)
            .ToPagedAsync(q.Page, q.PageSize, ct);
        return new PagedResult<UserDetail>(page.Data.Select(user => user.ToDetail()).ToList(), page.Pagination);
    }

    public async Task<UserDetail> GetAsync(long id, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Include(u => u.Role).ThenInclude(r => r.Permissions)
                       .Include(u => u.Photo)
                       .FirstOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw AppException.NotFound("Usuario no encontrado.");
        return user.ToDetail();
    }

    public async Task<UserDetail> CreateAsync(CreateUserRequest request, long currentUserId, CancellationToken ct)
    {
        var username = request.Username.Trim().ToLowerInvariant();
        var email = request.Email.Trim().ToLowerInvariant();

        await EnsureUniqueAsync(0, username, email, ct);
        var role = await GetActiveRoleAsync(request.Role.Id, ct);
        var actor = await actors.GetAsync(currentUserId, ct);
        EnsureCanAssign(actor, role);

        var user = new User
        {
            Username = username,
            Email = email,
            Password = hasher.Hash(request.Password),
            Name = request.Name.Trim(),
            Surname = request.Surname.Trim(),
            Blocked = request.Blocked,
            RoleId = role.Id
        };

        await unitOfWork.ExecuteInTransactionAsync(async transactionCt =>
        {
            if (request.Photo is not null)
            {
                user.Photo = await GetPhotoAsync(request.Photo.Id, transactionCt);
                user.PhotoId = user.Photo.Id;
            }
            db.Users.Add(user);
        }, ct);

        user.Role = role;
        return user.ToDetail();
    }

    public async Task<UserDetail> UpdateAsync(long id, UpdateUserRequest request, long currentUserId, CancellationToken ct)
    {
        var user = await db.Users.Include(u => u.Role).ThenInclude(r => r.Permissions)
                       .Include(u => u.Photo)
                       .FirstOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw AppException.NotFound("Usuario no encontrado.");

        EnsureCanModify(user, currentUserId);
        var actor = await actors.GetAsync(currentUserId, ct);
        actor.EnsureCanManageLevel(user.Role.Level);

        var username = request.Username.Trim().ToLowerInvariant();
        var email = request.Email.Trim().ToLowerInvariant();

        await EnsureUniqueAsync(id, username, email, ct);

        var roleChanged = request.Role.Id != user.RoleId;
        var role = roleChanged ? await GetActiveRoleAsync(request.Role.Id, ct) : user.Role;
        if (roleChanged)
            EnsureCanAssign(actor, role);
        var justBlocked = request.Blocked && !user.Blocked;

        var photoChanged = request.Photo is not null && request.Photo.Id != user.PhotoId;

        await unitOfWork.ExecuteInTransactionAsync(async transactionCt =>
        {
            user.Username = username;
            user.Email = email;
            user.Name = request.Name.Trim();
            user.Surname = request.Surname.Trim();
            user.Blocked = request.Blocked;
            user.RoleId = role.Id;
            user.Role = role;
            if (photoChanged)
            {
                user.Photo = await GetPhotoAsync(request.Photo!.Id, transactionCt);
                user.PhotoId = user.Photo.Id;
            }

            if (justBlocked)
                await RevokeTokensAsync(id, transactionCt);
        }, ct);

        permissions.InvalidateAll();

        return user.ToDetail();
    }

    public async Task DeleteAsync(long id, long currentUserId, CancellationToken ct)
    {
        var user = await db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw AppException.NotFound("Usuario no encontrado.");

        EnsureCanModify(user, currentUserId);
        var actor = await actors.GetAsync(currentUserId, ct);
        actor.EnsureCanManageLevel(user.Role.Level);

        await unitOfWork.ExecuteInTransactionAsync(async transactionCt =>
        {
            user.DeletedAt = DateTime.UtcNow;
            await RevokeTokensAsync(id, transactionCt);
        }, ct);

        permissions.InvalidateAll();
    }

    public async Task RestoreAsync(long id, long currentUserId, CancellationToken ct)
    {
        var user = await db.Users.IgnoreQueryFilters()
                       .Include(u => u.Role)
                       .FirstOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw AppException.NotFound("Usuario no encontrado.");
        if (user.DeletedAt is null)
            return;

        EnsureCanModify(user, currentUserId);
        var actor = await actors.GetAsync(currentUserId, ct);
        actor.EnsureCanManageLevel(user.Role.Level);

        await EnsureUniqueAsync(id, user.Username, user.Email, ct);
        user.DeletedAt = null;
        await unitOfWork.SaveChangesAsync(ct);
        permissions.InvalidateAll();
    }

    private static IOrderedQueryable<User> Sort(IQueryable<User> q, string? by, bool desc) =>
        by?.ToLowerInvariant() switch
        {
            "username" => desc ? q.OrderByDescending(u => u.Username) : q.OrderBy(u => u.Username),
            "email" => desc ? q.OrderByDescending(u => u.Email) : q.OrderBy(u => u.Email),
            "name" => desc ? q.OrderByDescending(u => u.Name) : q.OrderBy(u => u.Name),
            _ => desc ? q.OrderByDescending(u => u.CreatedAt) : q.OrderBy(u => u.CreatedAt),
        };

    private static (string? By, bool Desc) GetSort(string[]? sort, string defaultSort)
    {
        var value = sort?.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(value))
            return (defaultSort, false);

        var parts = value.Split(',', StringSplitOptions.TrimEntries);
        return (parts[0], parts.Length == 2 && parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase));
    }

    private static void EnsureCanAssign(Actor actor, Role role)
    {
        actor.EnsureCanManageLevel(role.Level);
        actor.EnsureCanGrant(role.Permissions.Select(permission => permission.Name));
    }

    private static void EnsureCanModify(User user, long currentUserId)
    {
        if (user.Id == currentUserId)
            throw AppException.Forbidden("No puedes modificar tu propio usuario desde la administración; usa tu perfil.");
        if (user.Role.Name == RoleNames.SuperAdmin)
            throw AppException.Conflict("El super admin está protegido y no se puede modificar.");
    }

    private async Task EnsureUniqueAsync(long excludeId, string username, string email, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(u => u.Id != excludeId && u.Email == email, ct))
            throw AppException.Conflict("El email ya está en uso.");
        if (await db.Users.AnyAsync(u => u.Id != excludeId && u.Username == username, ct))
            throw AppException.Conflict("El nombre de usuario ya está en uso.");
    }

    private async Task<Role> GetActiveRoleAsync(long roleId, CancellationToken ct)
    {
        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == roleId, ct)
                   ?? throw AppException.NotFound("Rol no encontrado.");
        if (!role.Active) throw AppException.Conflict("El rol está inactivo.");
        if (role.Name == RoleNames.SuperAdmin)
            throw AppException.Conflict("El rol SuperAdmin no se puede asignar desde la API.");
        return role;
    }

    private Task<Upload> GetPhotoAsync(long uploadId, CancellationToken ct) =>
        uploads.GetForAttachAsync(uploadId, new UploadAttachOptions(ResourceTypes: UploadAttachOptions.Images), ct);

    private Task<int> RevokeTokensAsync(long userId, CancellationToken ct) =>
        db.RefreshTokens.Where(t => t.UserId == userId && !t.Revoked)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Revoked, true), ct);
}
