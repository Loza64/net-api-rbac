using Microsoft.EntityFrameworkCore;
using Module.Application.Common;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Roles;
using Module.Application.Services;
using Module.Domain.Constants;
using Module.Domain.Entities;
using Module.Infrastructure.Persistence;
using Module.Test.Support;

namespace Module.Test.Unit.Services;

[Trait("Category", "security")]
public class RoleServiceTests : IDisposable
{
    private readonly UnitTestDb _db = new();
    private readonly FakePermissionService _permissions = new();
    private readonly List<AppDbContext> _contexts = [];

    [Fact]
    [Trait("Category", "positive")]
    public async Task CreateAsync_saves_a_role_below_the_actor_level_with_permissions_the_actor_has()
    {
        var (usersRead, _) = await AddCatalogAsync();
        var service = CreateService(ActorWith(50, "users.read"));

        var created = await service.CreateAsync(
            new CreateRoleRequest("EDITOR", Permissions: [new IdRequest(usersRead.Id)], Level: 49), 1, default);

        var saved = await LoadRoleAsync(created.Id);
        Assert.Equal(49, saved.Level);
        Assert.Equal(new[] { "users.read" }, saved.Permissions.Select(permission => permission.Name));
    }

    [Theory]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    [InlineData(50)]
    [InlineData(99)]
    public async Task CreateAsync_rejects_a_level_equal_to_or_above_the_actor(int level)
    {
        var service = CreateService(ActorWith(50));

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreateRoleRequest("EDITOR", Level: level), 1, default));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal(0, await CountRolesAsync());
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task CreateAsync_rejects_granting_a_permission_the_actor_does_not_have()
    {
        var (usersRead, rolesManage) = await AddCatalogAsync();
        var service = CreateService(ActorWith(50, "users.read"));

        var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(
            new CreateRoleRequest("EDITOR", Permissions: [new IdRequest(usersRead.Id), new IdRequest(rolesManage.Id)], Level: 10),
            1, default));

        Assert.Equal(403, exception.StatusCode);
        Assert.Contains("roles.manage", exception.Message);
        Assert.Equal(0, await CountRolesAsync());
    }

    [Theory]
    [Trait("Category", "negative")]
    [InlineData("SUPER_ADMIN")]
    [InlineData("super_admin")]
    public async Task CreateAsync_rejects_the_reserved_super_admin_name(string name)
    {
        var service = CreateService(ActorWith(RoleLevels.SuperAdmin));

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(new CreateRoleRequest(name, Level: 10), 1, default));

        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task CreateAsync_rejects_permissions_that_do_not_exist()
    {
        var service = CreateService(ActorWith(RoleLevels.SuperAdmin));

        var exception = await Assert.ThrowsAsync<AppException>(() => service.CreateAsync(
            new CreateRoleRequest("EDITOR", Permissions: [new IdRequest(999)], Level: 10), 1, default));

        Assert.Equal(404, exception.StatusCode);
        Assert.Contains("999", exception.Message);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task UpdateAsync_keeps_permissions_a_higher_role_granted_even_if_the_actor_lacks_them()
    {
        var (usersRead, rolesManage) = await AddCatalogAsync();
        var role = await _db.AddRoleAsync("EDITOR", 10, usersRead, rolesManage);
        var service = CreateService(ActorWith(50, "users.read"));

        await service.UpdateAsync(role.Id, new UpdateRoleRequest("EDITORS", true,
            [new IdRequest(usersRead.Id), new IdRequest(rolesManage.Id)]), 1, default);

        var saved = await LoadRoleAsync(role.Id);
        Assert.Equal("EDITORS", saved.Name);
        Assert.Equal(2, saved.Permissions.Count);
        Assert.Equal(1, _permissions.InvalidateCount);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    public async Task UpdateAsync_rejects_a_role_at_the_actor_level()
    {
        var role = await _db.AddRoleAsync("SUPERVISOR", 50);
        var service = CreateService(ActorWith(50));

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(role.Id, new UpdateRoleRequest("SUPERVISOR", false), 1, default));

        Assert.Equal(403, exception.StatusCode);
        Assert.True((await LoadRoleAsync(role.Id)).Active);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task UpdateAsync_rejects_raising_a_role_to_the_actor_level()
    {
        var role = await _db.AddRoleAsync("EDITOR", 10);
        var service = CreateService(ActorWith(50));

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(role.Id, new UpdateRoleRequest("EDITOR", true, Level: 50), 1, default));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal(10, (await LoadRoleAsync(role.Id)).Level);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task UpdateAsync_rejects_changing_the_level_of_a_base_role()
    {
        var role = await _db.AddRoleAsync(RoleNames.Admin, RoleLevels.Admin);
        var service = CreateService(ActorWith(RoleLevels.SuperAdmin));

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(role.Id, new UpdateRoleRequest(RoleNames.Admin, true, Level: 40), 1, default));

        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task UpdateAsync_rejects_renaming_a_base_role()
    {
        var role = await _db.AddRoleAsync(RoleNames.User, RoleLevels.User);
        var service = CreateService(ActorWith(RoleLevels.SuperAdmin));

        var exception = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(role.Id, new UpdateRoleRequest("CLIENTS", true), 1, default));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal(RoleNames.User, (await LoadRoleAsync(role.Id)).Name);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task The_super_admin_role_cannot_be_modified_even_by_the_super_admin()
    {
        var role = await _db.AddRoleAsync(RoleNames.SuperAdmin, RoleLevels.SuperAdmin);
        var service = CreateService(ActorWith(RoleLevels.SuperAdmin));

        var update = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(role.Id, new UpdateRoleRequest(RoleNames.SuperAdmin, false), 1, default));
        var setPermissions = await Assert.ThrowsAsync<AppException>(() =>
            service.SetPermissionsAsync(role.Id, new SetRolePermissionsRequest([]), 1, default));

        Assert.Equal(409, update.StatusCode);
        Assert.Equal(409, setPermissions.StatusCode);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task SetPermissionsAsync_replaces_the_permissions_and_invalidates_the_cache()
    {
        var (usersRead, rolesManage) = await AddCatalogAsync();
        var role = await _db.AddRoleAsync("EDITOR", 10, usersRead);
        var service = CreateService(ActorWith(50, "users.read", "roles.manage"));

        await service.SetPermissionsAsync(role.Id, new SetRolePermissionsRequest([rolesManage.Id]), 1, default);

        var saved = await LoadRoleAsync(role.Id);
        Assert.Equal(new[] { "roles.manage" }, saved.Permissions.Select(permission => permission.Name));
        Assert.Equal(1, _permissions.InvalidateCount);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task DeleteAsync_rejects_a_role_that_still_has_users()
    {
        var role = await _db.AddRoleAsync("EDITOR", 10);
        await _db.AddUserAsync("editor", role);
        var service = CreateService(ActorWith(50));

        var exception = await Assert.ThrowsAsync<AppException>(() => service.DeleteAsync(role.Id, 1, default));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal(1, await CountRolesAsync());
    }

    [Theory]
    [Trait("Category", "negative")]
    [InlineData(RoleNames.Admin, RoleLevels.Admin)]
    [InlineData(RoleNames.User, RoleLevels.User)]
    public async Task DeleteAsync_rejects_base_roles(string name, int level)
    {
        var role = await _db.AddRoleAsync(name, level);
        var service = CreateService(ActorWith(RoleLevels.SuperAdmin));

        var exception = await Assert.ThrowsAsync<AppException>(() => service.DeleteAsync(role.Id, 1, default));

        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task DeleteAsync_soft_deletes_and_invalidates_the_cache()
    {
        var role = await _db.AddRoleAsync("EDITOR", 10);
        var service = CreateService(ActorWith(50));

        await service.DeleteAsync(role.Id, 1, default);

        await using var db = _db.NewContext();
        var deleted = await db.Roles.IgnoreQueryFilters().SingleAsync(r => r.Id == role.Id);
        Assert.NotNull(deleted.DeletedAt);
        Assert.Equal(0, await CountRolesAsync());
        Assert.Equal(1, _permissions.InvalidateCount);
    }

    private static Actor ActorWith(int level, params string[] permissions) =>
        new(1, level, permissions.ToHashSet());

    private RoleService CreateService(Actor actor)
    {
        var context = _db.NewContext();
        _contexts.Add(context);
        return new RoleService(context, context, _permissions, new StubActorProvider(actor));
    }

    private async Task<(Permission UsersRead, Permission RolesManage)> AddCatalogAsync()
    {
        var permissions = await _db.AddPermissionsAsync("users.read", "roles.manage");
        return (permissions[0], permissions[1]);
    }

    private async Task<Role> LoadRoleAsync(long id)
    {
        await using var db = _db.NewContext();
        return await db.Roles.Include(r => r.Permissions).SingleAsync(r => r.Id == id);
    }

    private async Task<int> CountRolesAsync()
    {
        await using var db = _db.NewContext();
        return await db.Roles.CountAsync();
    }

    public void Dispose()
    {
        foreach (var context in _contexts)
            context.Dispose();
        _db.Dispose();
    }
}
