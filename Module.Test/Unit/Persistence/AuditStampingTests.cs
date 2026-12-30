using Microsoft.EntityFrameworkCore;
using Module.Domain.Entities;
using Module.Test.Support;

namespace Module.Test.Unit.Persistence;

public class AuditStampingTests : IDisposable
{
    private readonly UnitTestDb _db = new();

    [Fact]
    [Trait("Category", "positive")]
    public async Task Creating_stores_the_current_user_as_creator_and_last_editor()
    {
        var (admin, _) = await AddUsersAsync();

        var role = await CreateRoleAsync("EDITOR", admin.Id);

        var saved = await LoadRoleAsync(role.Id);
        Assert.Equal(admin.Id, saved.CreatedById);
        Assert.Equal(admin.Id, saved.UpdatedById);
        Assert.Null(saved.DeletedById);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Updating_stores_who_changed_it_and_keeps_the_creator()
    {
        var (admin, editor) = await AddUsersAsync();
        var role = await CreateRoleAsync("EDITOR", admin.Id);

        await using (var db = _db.NewContext(new FakeCurrentUser(editor.Id)))
        {
            var tracked = await db.Roles.SingleAsync(r => r.Id == role.Id);
            tracked.Name = "EDITORS";
            await db.SaveChangesAsync();
        }

        var saved = await LoadRoleAsync(role.Id);
        Assert.Equal(admin.Id, saved.CreatedById);
        Assert.Equal(editor.Id, saved.UpdatedById);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Soft_delete_stores_who_deleted_and_restore_clears_it()
    {
        var (admin, editor) = await AddUsersAsync();
        var role = await CreateRoleAsync("EDITOR", admin.Id);

        await SetDeletedAtAsync(role.Id, DateTime.UtcNow, editor.Id);
        var deleted = await LoadRoleAsync(role.Id);
        await SetDeletedAtAsync(role.Id, null, admin.Id);
        var restored = await LoadRoleAsync(role.Id);

        Assert.Equal(editor.Id, deleted.DeletedById);
        Assert.Null(restored.DeletedById);
        Assert.Equal(admin.Id, restored.UpdatedById);
    }

    [Fact]
    [Trait("Category", "boundary")]
    public async Task Without_a_session_the_audit_columns_stay_null()
    {
        var role = await CreateRoleAsync("EDITOR", userId: null);

        var saved = await LoadRoleAsync(role.Id);
        Assert.Null(saved.CreatedById);
        Assert.Null(saved.UpdatedById);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Audit_columns_must_reference_an_existing_user()
    {
        var exception = await Record.ExceptionAsync(() => CreateRoleAsync("EDITOR", userId: 999));

        Assert.IsType<DbUpdateException>(exception);
    }

    private async Task<(User Admin, User Editor)> AddUsersAsync()
    {
        var role = await _db.AddRoleAsync("STAFF", 60);
        return (await _db.AddUserAsync("admin", role), await _db.AddUserAsync("editor", role));
    }

    private async Task<Role> CreateRoleAsync(string name, long? userId)
    {
        await using var db = _db.NewContext(new FakeCurrentUser(userId));
        var role = new Role { Name = name, Level = 10 };
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        return role;
    }

    private async Task SetDeletedAtAsync(long roleId, DateTime? deletedAt, long userId)
    {
        await using var db = _db.NewContext(new FakeCurrentUser(userId));
        var role = await db.Roles.IgnoreQueryFilters().SingleAsync(r => r.Id == roleId);
        role.DeletedAt = deletedAt;
        await db.SaveChangesAsync();
    }

    private async Task<Role> LoadRoleAsync(long id)
    {
        await using var db = _db.NewContext();
        return await db.Roles.IgnoreQueryFilters().SingleAsync(r => r.Id == id);
    }

    public void Dispose() => _db.Dispose();
}
