using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Module.Application.Contracts.Auth;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Permissions;
using Module.Application.Contracts.Roles;
using Module.Application.Contracts.Users;
using Module.Domain.Constants;

namespace Module.Test.Integration;

[Trait("Category", "integration")]
[Trait("Category", "security")]
public class RoleHierarchyApiTests : ModuleApiTestBase
{
    private static readonly string[] AdminPermissions =
    [
        PermissionNames.UsersRead, PermissionNames.UsersManage,
        PermissionNames.RolesRead, PermissionNames.RolesManage
    ];

    [Fact]
    [Trait("Category", "positive")]
    public async Task Base_roles_have_fixed_levels()
    {
        await LoginAsSuperAdminAsync();
        var roles = await GetRolesAsync(Client);

        Assert.Equal(RoleLevels.SuperAdmin, roles[RoleNames.SuperAdmin].Level);
        Assert.Equal(RoleLevels.Admin, roles[RoleNames.Admin].Level);
        Assert.Equal(RoleLevels.User, roles[RoleNames.User].Level);

        using var changeLevel = await Client.PutAsJsonAsync($"/api/roles/{roles[RoleNames.User].Id}",
            new UpdateRoleRequest(RoleNames.User, true, Level: 10));
        using var reserved = await Client.PostAsJsonAsync("/api/roles",
            new CreateRoleRequest("Owner", Level: RoleLevels.SuperAdmin));

        Assert.Equal(HttpStatusCode.Conflict, changeLevel.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reserved.StatusCode);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Admin_manages_roles_and_users_below_their_level()
    {
        var (admin, _) = await CreateAdminClientAsync();
        var usersRead = (await GetPermissionsAsync(Client))[PermissionNames.UsersRead];

        using var createRole = await admin.PostAsJsonAsync("/api/roles",
            new CreateRoleRequest("Supervisor", Permissions: [new IdRequest(usersRead)], Level: 30));
        var supervisor = await createRole.Content.ReadFromJsonAsync<RoleDetail>();
        using var createUser = await admin.PostAsJsonAsync("/api/users", NewUser(supervisor!.Id));

        Assert.Equal(HttpStatusCode.Created, createRole.StatusCode);
        Assert.Equal(30, supervisor.Level);
        Assert.Equal(HttpStatusCode.Created, createUser.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Admin_cannot_manage_their_own_level_or_above()
    {
        var (admin, _) = await CreateAdminClientAsync();
        var roles = await GetRolesAsync(admin);
        var adminRole = roles[RoleNames.Admin];

        using var createPeerRole = await admin.PostAsJsonAsync("/api/roles",
            new CreateRoleRequest("Manager", Level: RoleLevels.Admin));
        using var createAdminUser = await admin.PostAsJsonAsync("/api/users", NewUser(adminRole.Id));
        using var editOwnRole = await admin.PutAsJsonAsync($"/api/roles/{adminRole.Id}/permissions",
            new SetRolePermissionsRequest(adminRole.Permissions.Select(p => p.Id).ToList()));

        using var peerCreated = await Client.PostAsJsonAsync("/api/users", NewUser(adminRole.Id));
        var peer = await peerCreated.Content.ReadFromJsonAsync<UserDetail>();
        using var editPeer = await admin.PutAsJsonAsync($"/api/users/{peer!.Id}", new UpdateUserRequest(
            peer.Username, peer.Name, peer.Surname, true, peer.Email, new IdRequest(adminRole.Id)));

        Assert.Equal(HttpStatusCode.Forbidden, createPeerRole.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, createAdminUser.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, editOwnRole.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, editPeer.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Nobody_grants_permissions_they_do_not_have()
    {
        var (admin, _) = await CreateAdminClientAsync();
        var uploadsDelete = (await GetPermissionsAsync(Client))[PermissionNames.UploadsDelete];

        using var response = await admin.PostAsJsonAsync("/api/roles",
            new CreateRoleRequest("Cashier", Permissions: [new IdRequest(uploadsDelete)], Level: 10));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(PermissionNames.UploadsDelete, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Nobody_assigns_a_role_with_permissions_they_do_not_have()
    {
        var (admin, _) = await CreateAdminClientAsync();
        var permissions = await GetPermissionsAsync(Client);

        using var bodegaCreated = await Client.PostAsJsonAsync("/api/roles", new CreateRoleRequest(
            "Bodega", Permissions: [new IdRequest(permissions[PermissionNames.UploadsDelete])], Level: 20));
        var bodega = await bodegaCreated.Content.ReadFromJsonAsync<RoleDetail>();

        using var supervisorCreated = await admin.PostAsJsonAsync("/api/roles", new CreateRoleRequest(
            "Supervisor", Permissions: [new IdRequest(permissions[PermissionNames.UsersRead])], Level: 30));
        var supervisor = await supervisorCreated.Content.ReadFromJsonAsync<RoleDetail>();
        using var memberCreated = await admin.PostAsJsonAsync("/api/users", NewUser(supervisor!.Id));
        var member = await memberCreated.Content.ReadFromJsonAsync<UserDetail>();

        using var puppet = await admin.PostAsJsonAsync("/api/users", NewUser(bodega!.Id));
        using var promote = await admin.PutAsJsonAsync($"/api/users/{member!.Id}", new UpdateUserRequest(
            member.Username, member.Name, member.Surname, false, member.Email, new IdRequest(bodega.Id)));

        var registered = await RegisterAsync(CreateRegistration());
        using var keepRole = await admin.PutAsJsonAsync($"/api/users/{registered.Data.Id}", new UpdateUserRequest(
            registered.Data.Username, "Renamed", registered.Data.Surname, false, registered.Data.Email,
            new IdRequest(registered.Data.Role.Id)));

        Assert.Equal(HttpStatusCode.Created, bodegaCreated.StatusCode);
        Assert.Equal(HttpStatusCode.Created, memberCreated.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, puppet.StatusCode);
        Assert.Contains(PermissionNames.UploadsDelete, await puppet.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, promote.StatusCode);
        Assert.Equal(HttpStatusCode.OK, keepRole.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Users_cannot_modify_themselves_and_super_admin_is_untouchable()
    {
        var (admin, adminAuth) = await CreateAdminClientAsync();
        var superAdmin = await LoginAsSuperAdminAsync();

        using var adminEditsSelf = await admin.PutAsJsonAsync($"/api/users/{adminAuth.Data.Id}", ToUpdate(adminAuth));
        using var superAdminEditsSelf = await Client.PutAsJsonAsync($"/api/users/{superAdmin.Data.Id}", ToUpdate(superAdmin));
        using var adminEditsSuperAdmin = await admin.PutAsJsonAsync($"/api/users/{superAdmin.Data.Id}", ToUpdate(superAdmin));
        using var adminDeletesSuperAdmin = await admin.DeleteAsync($"/api/users/{superAdmin.Data.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, adminEditsSelf.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, superAdminEditsSelf.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, adminEditsSuperAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, adminDeletesSuperAdmin.StatusCode);
    }

    private async Task<(HttpClient Client, AuthResponse Auth)> CreateAdminClientAsync()
    {
        await LoginAsSuperAdminAsync();
        var roles = await GetRolesAsync(Client);
        var permissions = await GetPermissionsAsync(Client);
        var adminRole = roles[RoleNames.Admin];

        using var grant = await Client.PutAsJsonAsync($"/api/roles/{adminRole.Id}/permissions",
            new SetRolePermissionsRequest(AdminPermissions.Select(name => permissions[name]).ToList()));
        Assert.Equal(HttpStatusCode.OK, grant.StatusCode);

        var request = NewUser(adminRole.Id);
        using var created = await Client.PostAsJsonAsync("/api/users", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var client = Factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(request.Username, request.Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth);
    }

    private static async Task<Dictionary<string, RoleDetail>> GetRolesAsync(HttpClient client)
    {
        var page = await client.GetFromJsonAsync<PagedResult<RoleDetail>>("/api/roles?PageSize=100");
        return page!.Data.ToDictionary(role => role.Name);
    }

    private static async Task<Dictionary<string, long>> GetPermissionsAsync(HttpClient client)
    {
        var page = await client.GetFromJsonAsync<PagedResult<PermissionDto>>("/api/permissions?PageSize=100");
        return page!.Data.ToDictionary(permission => permission.Name, permission => permission.Id);
    }

    private static CreateUserRequest NewUser(long roleId) =>
        new($"user-{Guid.NewGuid():N}"[..20], $"{Guid.NewGuid():N}@example.com", "StrongPassword123",
            "Hierarchy", "Test", new IdRequest(roleId));

    private static UpdateUserRequest ToUpdate(AuthResponse auth) =>
        new(auth.Data.Username, "Changed", auth.Data.Surname, false, auth.Data.Email, new IdRequest(auth.Data.Role.Id));
}
