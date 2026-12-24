using Microsoft.EntityFrameworkCore;
using Module.Application.Common;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Users;
using Module.Application.Services;
using Module.Domain.Constants;
using Module.Domain.Entities;
using Module.Infrastructure.Persistence;
using Module.Test.Support;

namespace Module.Test.Unit.Services;

[Trait("Category", "security")]
public class UserServiceTests : IDisposable
{
    private const long ActorId = 1000;

    private readonly UnitTestDb _db = new();
    private readonly FakePermissionService _permissions = new();
    private readonly List<AppDbContext> _contexts = [];

    [Fact]
    [Trait("Category", "positive")]
    public async Task CreateAsync_assigns_a_lower_role_whose_permissions_the_actor_has()
    {
        var permissions = await _db.AddPermissionsAsync("users.read");
        var role = await _db.AddRoleAsync("EDITOR", 10, permissions);
        var service = CreateService(ActorWith(50, "users.read"));

        var created = await service.CreateAsync(NewUser(role.Id), ActorId, default);

        Assert.Equal(role.Id, (await LoadUserAsync(created.Id)).RoleId);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task CreateAsync_rejects_a_role_with_permissions_the_actor_does_not_have()
    {
        var permissions = await _db.AddPermissionsAsync("users.read", "roles.manage");
        var role = await _db.AddRoleAsync("EDITOR", 10, permissions);
        var service = CreateService(ActorWith(50, "users.read"));

        var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(NewUser(role.Id), ActorId, default));

        Assert.Equal(403, exception.StatusCode);
        Assert.Contains("roles.manage", exception.Message);
        Assert.Equal(0, await CountUsersAsync());
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    public async Task CreateAsync_rejects_a_role_at_the_actor_level()
    {
        var role = await _db.AddRoleAsync("SUPERVISOR", 50);
        var service = CreateService(ActorWith(50));

        var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(NewUser(role.Id), ActorId, default));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal(0, await CountUsersAsync());
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task CreateAsync_never_assigns_the_super_admin_role()
    {
        var role = await _db.AddRoleAsync(RoleNames.SuperAdmin, RoleLevels.SuperAdmin);
        var service = CreateService(ActorWith(RoleLevels.SuperAdmin));

        var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(NewUser(role.Id), ActorId, default));

        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task CreateAsync_rejects_an_inactive_role()
    {
        var role = await _db.AddRoleAsync("EDITOR", 10);
        await using (var db = _db.NewContext())
            await db.Roles.Where(r => r.Id == role.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.Active, false));
        var service = CreateService(ActorWith(50));

        var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(NewUser(role.Id), ActorId, default));

        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task UpdateAsync_rejects_editing_your_own_user()
    {
        var role = await _db.AddRoleAsync("EDITOR", 10);
        var self = await _db.AddUserAsync("self", role);
        var service = CreateService(ActorWith(50));

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(self.Id, EditOf(self, blocked: true), self.Id, default));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task UpdateAsync_rejects_editing_the_super_admin()
    {
        var role = await _db.AddRoleAsync(RoleNames.SuperAdmin, RoleLevels.SuperAdmin);
        var root = await _db.AddUserAsync("root", role);
        var service = CreateService(ActorWith(RoleLevels.SuperAdmin));

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(root.Id, EditOf(root, blocked: true), ActorId, default));

        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    public async Task UpdateAsync_rejects_a_user_at_the_actor_level()
    {
        var role = await _db.AddRoleAsync("SUPERVISOR", 50);
        var peer = await _db.AddUserAsync("peer", role);
        var service = CreateService(ActorWith(50));

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(peer.Id, EditOf(peer, blocked: true), ActorId, default));

        Assert.Equal(403, exception.StatusCode);
        Assert.False((await LoadUserAsync(peer.Id)).Blocked);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Blocking_a_user_revokes_their_refresh_tokens_and_invalidates_the_cache()
    {
        var role = await _db.AddRoleAsync("EDITOR", 10);
        var user = await _db.AddUserAsync("editor", role);
        await AddRefreshTokenAsync(user.Id);
        var service = CreateService(ActorWith(50));

        await service.UpdateAsync(user.Id, EditOf(user, blocked: true), ActorId, default);

        await using var db = _db.NewContext();
        Assert.True((await db.Users.SingleAsync(u => u.Id == user.Id)).Blocked);
        Assert.True((await db.RefreshTokens.SingleAsync()).Revoked);
        Assert.Equal(1, _permissions.InvalidateCount);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    public async Task DeleteAsync_rejects_a_user_at_the_actor_level()
    {
        var role = await _db.AddRoleAsync("SUPERVISOR", 50);
        var peer = await _db.AddUserAsync("peer", role);
        var service = CreateService(ActorWith(50));

        var exception = await Assert.ThrowsAsync<AppException>(() => service.DeleteAsync(peer.Id, ActorId, default));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal(1, await CountUsersAsync());
    }

    private static Actor ActorWith(int level, params string[] permissions) =>
        new(ActorId, level, permissions.ToHashSet());

    private static CreateUserRequest NewUser(long roleId) =>
        new("nuevo", "nuevo@unit.test", "Secret123", "Nuevo", "Usuario", new IdRequest(roleId));

    private static UpdateUserRequest EditOf(User user, bool blocked) =>
        new(user.Username, user.Name, user.Surname, blocked, user.Email, new IdRequest(user.RoleId));

    private UserService CreateService(Actor actor)
    {
        var context = _db.NewContext();
        _contexts.Add(context);
        return new UserService(context, context, new FakePasswordHasher(), _permissions, null!, new StubActorProvider(actor));
    }

    private async Task AddRefreshTokenAsync(long userId)
    {
        await using var db = _db.NewContext();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            Token = Guid.NewGuid().ToString("N"),
            FamilyId = Guid.NewGuid(),
            ExpiresAt = DateTime.UtcNow.AddDays(1)
        });
        await db.SaveChangesAsync();
    }

    private async Task<User> LoadUserAsync(long id)
    {
        await using var db = _db.NewContext();
        return await db.Users.SingleAsync(u => u.Id == id);
    }

    private async Task<int> CountUsersAsync()
    {
        await using var db = _db.NewContext();
        return await db.Users.CountAsync();
    }

    public void Dispose()
    {
        foreach (var context in _contexts)
            context.Dispose();
        _db.Dispose();
    }
}
