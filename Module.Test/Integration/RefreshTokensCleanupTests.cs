using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Module.Application.Contracts.Auth;
using Module.Domain.Entities;
using Module.Infrastructure.Jobs;
using Module.Infrastructure.Persistence;

namespace Module.Test.Integration;

[Trait("Category", "integration")]
[Trait("Category", "security")]
public class RefreshTokensCleanupTests : ModuleApiTestBase
{
    [Fact]
    [Trait("Category", "positive")]
    public async Task Cleanup_removes_dead_families_and_keeps_live_ones_with_their_used_tokens()
    {
        var registration = CreateRegistration();
        var signup = await RegisterAsync(registration);

        using (var logout = await Client.PostAsJsonAsync("/api/auth/logout", new LogoutRequest(signup.RefreshToken)))
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var login = await LoginAsync(registration.Username, registration.Password);
        using var refreshResponse = await Client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(login.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        var rotated = (await refreshResponse.Content.ReadFromJsonAsync<AuthResponse>())!;

        var expiredFamily = Guid.NewGuid();
        await WithDbAsync(async db =>
        {
            db.RefreshTokens.Add(new RefreshToken
            {
                UserId = signup.Data.Id,
                Token = Convert.ToHexString(Guid.NewGuid().ToByteArray()),
                FamilyId = expiredFamily,
                ExpiresAt = DateTime.UtcNow.AddDays(-1)
            });
            await db.SaveChangesAsync();
        });

        var deleted = await GetJob().RunOnceAsync(CancellationToken.None);

        var remaining = await WithDbAsync(db => db.RefreshTokens.AsNoTracking()
            .Where(t => t.UserId == signup.Data.Id).ToListAsync());
        Assert.Equal(2, deleted);
        Assert.Equal(2, remaining.Count);
        Assert.Single(remaining.Select(t => t.FamilyId).Distinct());
        Assert.Contains(remaining, t => t.Used);
        Assert.Contains(remaining, t => !t.Used && !t.Revoked);

        using var reuse = await Client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(login.RefreshToken));
        using var afterReuse = await Client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(rotated.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    private RefreshTokensCleanupJob GetJob() =>
        Factory.Services.GetServices<IHostedService>().OfType<RefreshTokensCleanupJob>().Single();

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task WithDbAsync(Func<AppDbContext, Task> action) =>
        WithDbAsync(async db => { await action(db); return true; });

    private async Task<AuthResponse> LoginAsync(string username, string password)
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }
}
