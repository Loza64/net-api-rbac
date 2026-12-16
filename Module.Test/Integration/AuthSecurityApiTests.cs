using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Module.Application.Contracts.Auth;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Profile;
using Module.Application.Contracts.Roles;

namespace Module.Test.Integration;

[Trait("Category", "integration")]
[Trait("Category", "security")]
public class AuthSecurityApiTests : ModuleApiTestBase
{
    [Fact]
    [Trait("Category", "positive")]
    public async Task Signup_assigns_the_USER_role_with_only_upload_permission()
    {
        var auth = await RegisterAsync(CreateRegistration());
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        var profile = await Client.GetFromJsonAsync<ProfileResponse>("/api/auth/profile");
        var usersResponse = await Client.GetAsync("/api/users");

        Assert.Equal("USER", profile!.Role.Name);
        Assert.Equal(new[] { "uploads.create" }, profile.Role.Permissions.Select(p => p.Name));
        Assert.Equal(HttpStatusCode.Forbidden, usersResponse.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Base_roles_cannot_be_renamed_or_deleted()
    {
        await LoginAsSuperAdminAsync();
        var userRole = (await Client.GetFromJsonAsync<PagedResult<RoleDetail>>("/api/roles"))!
            .Data.Single(role => role.Name == "USER");

        var rename = await Client.PutAsJsonAsync($"/api/roles/{userRole.Id}", new UpdateRoleRequest("CUSTOMER", true));
        var delete = await Client.DeleteAsync($"/api/roles/{userRole.Id}");

        Assert.Equal(HttpStatusCode.Conflict, rename.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Login_with_unknown_user_is_rejected_like_a_wrong_password()
    {
        var unknownUser = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody-here", "StrongPassword123"));
        var wrongPassword = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("superadmin", "WrongPassword123"));

        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(await ReadErrorWithoutTraceIdAsync(wrongPassword), await ReadErrorWithoutTraceIdAsync(unknownUser));
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Auth_endpoints_are_rate_limited()
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 11; i++)
        {
            using var response = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody-here", "StrongPassword123"));
            statuses.Add(response.StatusCode);
        }

        Assert.All(statuses.Take(10), status => Assert.Equal(HttpStatusCode.Unauthorized, status));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[10]);
    }
}
