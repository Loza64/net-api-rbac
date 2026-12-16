using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Module.Application.Contracts.Auth;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Roles;
using Module.Application.Contracts.Users;
using Module.Infrastructure.Persistence;

namespace Module.Test.Integration;

[Trait("Category", "integration")]
[Trait("Category", "security")]
public class AccessControlApiTests : ModuleApiTestBase
{
    [Fact]
    [Trait("Category", "positive")]
    public async Task Public_health_check_answers_without_authentication()
    {
        var response = await Client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Deactivating_a_role_cuts_profile_access_before_the_token_expires()
    {
        var user = await RegisterAsync(CreateRegistration());
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.Token);
        using var before = await Client.GetAsync("/api/auth/profile");

        using var admin = Factory.CreateClient();
        var adminAuth = await LoginAsync(admin, "superadmin", "TestAdmin123!");
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.Token);
        using var deactivate = await admin.PutAsJsonAsync(
            $"/api/roles/{user.Data.Role.Id}", new UpdateRoleRequest(user.Data.Role.Name, false));

        using var after = await Client.GetAsync("/api/auth/profile");

        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Blocked_user_loses_access_to_profile_endpoints()
    {
        var user = await RegisterAsync(CreateRegistration());
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.Token);

        using var admin = Factory.CreateClient();
        var adminAuth = await LoginAsync(admin, "superadmin", "TestAdmin123!");
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.Token);
        using var block = await admin.PutAsJsonAsync($"/api/users/{user.Data.Id}", new UpdateUserRequest(
            user.Data.Username, user.Data.Name, user.Data.Surname, true, user.Data.Email,
            new IdRequest(user.Data.Role.Id)));

        using var after = await Client.GetAsync("/api/auth/profile");

        Assert.Equal(HttpStatusCode.OK, block.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Account_locks_after_five_failed_logins_with_the_same_generic_error()
    {
        var registration = CreateRegistration();
        await RegisterAsync(registration);

        string? wrongPasswordBody = null;
        for (var i = 0; i < 5; i++)
        {
            using var failed = await Client.PostAsJsonAsync(
                "/api/auth/login", new LoginRequest(registration.Username, "WrongPassword123"));
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
            wrongPasswordBody = await ReadErrorWithoutTraceIdAsync(failed);
        }

        using var locked = await Client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(registration.Username, registration.Password));

        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Equal(wrongPasswordBody, await ReadErrorWithoutTraceIdAsync(locked));
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Successful_login_resets_failed_attempts()
    {
        var registration = CreateRegistration();
        var user = await RegisterAsync(registration);

        for (var i = 0; i < 4; i++)
        {
            using var failed = await Client.PostAsJsonAsync(
                "/api/auth/login", new LoginRequest(registration.Username, "WrongPassword123"));
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        await LoginAsync(Client, registration.Username, registration.Password);

        using var scope = Factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .Users.AsNoTracking().SingleAsync(u => u.Id == user.Data.Id);
        Assert.Equal(0, stored.FailedLoginCount);
        Assert.Null(stored.LockoutUntil);
    }

    private static async Task<AuthResponse> LoginAsync(HttpClient client, string username, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }
}
