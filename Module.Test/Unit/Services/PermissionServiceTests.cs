using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Module.Domain.Constants;
using Module.Domain.Entities;
using Module.Infrastructure.Auth;
using Module.Infrastructure.Persistence;
using Module.Test.Support;

namespace Module.Test.Unit.Services;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PermissionCacheCollection
{
    public const string Name = "permission-cache";
}

[Collection(PermissionCacheCollection.Name)]
[Trait("Category", "security")]
public class PermissionServiceTests : IDisposable
{
    private readonly UnitTestDb _db = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly List<AppDbContext> _contexts = [];

    [Fact]
    [Trait("Category", "positive")]
    public async Task Returns_the_permissions_of_the_user_role()
    {
        var permissions = await _db.AddPermissionsAsync("users.read", "roles.manage", "system.read");
        var role = await _db.AddRoleAsync("EDITOR", 10, permissions[0], permissions[1]);
        var user = await _db.AddUserAsync("editor", role);

        var granted = await CreateService().GetPermissionsAsync(user.Id);

        Assert.Equal(new[] { "roles.manage", "users.read" }, granted.Order());
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task The_super_admin_gets_the_whole_catalog_even_without_assigned_permissions()
    {
        await _db.AddPermissionsAsync("users.read", "roles.manage", "system.read");
        var role = await _db.AddRoleAsync(RoleNames.SuperAdmin, RoleLevels.SuperAdmin);
        var user = await _db.AddUserAsync("root", role);

        var granted = await CreateService().GetPermissionsAsync(user.Id);

        Assert.Equal(3, granted.Count);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task A_blocked_user_has_no_permissions_and_is_not_active()
    {
        var permissions = await _db.AddPermissionsAsync("users.read");
        var role = await _db.AddRoleAsync("EDITOR", 10, permissions);
        var user = await _db.AddUserAsync("editor", role, blocked: true);
        var service = CreateService();

        Assert.Empty(await service.GetPermissionsAsync(user.Id));
        Assert.False(await service.IsActiveAsync(user.Id));
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task A_user_with_an_inactive_role_is_not_active()
    {
        var role = await _db.AddRoleAsync("EDITOR", 10);
        var user = await _db.AddUserAsync("editor", role);
        await using (var db = _db.NewContext())
            await db.Roles.Where(r => r.Id == role.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.Active, false));

        Assert.False(await CreateService().IsActiveAsync(user.Id));
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task An_unknown_user_is_not_active()
    {
        Assert.False(await CreateService().IsActiveAsync(999));
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Permissions_are_cached_until_InvalidateAll()
    {
        var permissions = await _db.AddPermissionsAsync("users.read", "roles.manage");
        var role = await _db.AddRoleAsync("EDITOR", 10, permissions[0]);
        var user = await _db.AddUserAsync("editor", role);
        var service = CreateService();

        Assert.Single(await service.GetPermissionsAsync(user.Id));
        await GrantAsync(role.Id, permissions[1]);

        var cached = await CreateService().GetPermissionsAsync(user.Id);
        service.InvalidateAll();
        var fresh = await CreateService().GetPermissionsAsync(user.Id);

        Assert.Single(cached);
        Assert.Equal(2, fresh.Count);
    }

    private PermissionService CreateService()
    {
        var context = _db.NewContext();
        _contexts.Add(context);
        return new PermissionService(context, _cache);
    }

    private async Task GrantAsync(long roleId, Permission permission)
    {
        await using var db = _db.NewContext();
        var role = await db.Roles.Include(r => r.Permissions).SingleAsync(r => r.Id == roleId);
        role.Permissions.Add(await db.Permissions.SingleAsync(p => p.Id == permission.Id));
        await db.SaveChangesAsync();
    }

    public void Dispose()
    {
        foreach (var context in _contexts)
            context.Dispose();
        _cache.Dispose();
        _db.Dispose();
    }
}
