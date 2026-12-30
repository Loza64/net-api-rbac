using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Module.Application.Contracts.Auth;
using Module.Application.Contracts.Roles;
using Module.Infrastructure.Persistence;
using System.Net;
using System.Net.Http.Json;

namespace Module.Test.Integration;

[Trait("Category", "integration")]
public class AuditApiTests : ModuleApiTestBase
{
    [Fact]
    [Trait("Category", "positive")]
    public async Task The_logged_in_user_is_recorded_as_creator_editor_and_deleter()
    {
        var session = await LoginAsSuperAdminAsync();

        using var create = await Client.PostAsJsonAsync("/api/roles", new CreateRoleRequest("Auditores", Level: 10));
        var role = await create.Content.ReadFromJsonAsync<RoleDetail>();
        using var update = await Client.PutAsJsonAsync($"/api/roles/{role!.Id}", new UpdateRoleRequest("Auditoria", true));
        using var delete = await Client.DeleteAsync($"/api/roles/{role.Id}");

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.Roles.IgnoreQueryFilters().SingleAsync(r => r.Id == role.Id);
        Assert.Equal(session.Data.Id, saved.CreatedById);
        Assert.Equal(session.Data.Id, saved.UpdatedById);
        Assert.Equal(session.Data.Id, saved.DeletedById);
    }

    [Fact]
    [Trait("Category", "boundary")]
    public async Task Public_signup_has_no_creator()
    {
        var session = await RegisterAsync(new RegisterRequest(
            "audit.user", "audit.user@module.test", "Password123", "Audit", "User"));

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == session.Data.Id);
        Assert.Null(user.CreatedById);
    }
}
