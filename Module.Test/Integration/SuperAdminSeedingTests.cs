using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Module.Application.Contracts.Auth;
using Module.Application.Contracts.Profile;
using Module.Domain.Constants;
using Module.Infrastructure.Persistence;
using Module.Infrastructure.Persistence.Seeding;
using System.Net;
using System.Net.Http.Json;

namespace Module.Test.Integration;

[Trait("Category", "integration")]
[Trait("Category", "security")]
public class SuperAdminSeedingTests : ModuleApiTestBase
{
    [Fact]
    [Trait("Category", "positive")]
    public async Task Seeding_again_does_not_overwrite_an_existing_super_admin()
    {
        await LoginAsSuperAdminAsync();
        using var change = await Client.PatchAsJsonAsync("/api/auth/profile/password",
            new ChangePasswordRequest("TestAdmin123!", "NewAdmin456!", "NewAdmin456!"));
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

        await DbSeeder.SeedAsync(Factory.Services, migrate: false);

        using var oldPassword = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("superadmin", "TestAdmin123!"));
        using var newPassword = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("superadmin", "NewAdmin456!"));
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newPassword.StatusCode);
        Assert.Equal(1, await CountSuperAdminsAsync());
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Super_admin_changes_their_own_username_and_email_from_the_profile()
    {
        var session = await LoginAsSuperAdminAsync();

        using var update = await Client.PatchAsJsonAsync("/api/auth/profile",
            new UpdateProfileRequest("root.admin", session.Data.Name, session.Data.Surname, "root@module.test"));
        await DbSeeder.SeedAsync(Factory.Services, migrate: false);
        using var login = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("root.admin", "TestAdmin123!"));

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(1, await CountSuperAdminsAsync());
    }

    private async Task<int> CountSuperAdminsAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Users.CountAsync(u => u.Role.Name == RoleNames.SuperAdmin);
    }
}
