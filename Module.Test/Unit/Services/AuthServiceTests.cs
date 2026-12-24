using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Module.Application.Common;
using Module.Application.Contracts.Auth;
using Module.Application.Services;
using Module.Domain.Constants;
using Module.Domain.Entities;
using Module.Infrastructure.Auth;
using Module.Infrastructure.Persistence;
using Module.Test.Support;

namespace Module.Test.Unit.Services;

[Trait("Category", "security")]
public class AuthServiceTests : IDisposable
{
    private const string Password = "Secret123";

    private readonly UnitTestDb _db = new();
    private readonly List<AppDbContext> _contexts = [];
    private readonly TokenService _tokens = new(Options.Create(new JwtSettings
    {
        Issuer = "unit-test",
        Audience = "unit-test-client",
        Key = "Unit.Test.Signing.Key.Must.Have.At.Least.32.Characters",
        AccessTokenMinutes = 15,
        RefreshTokenDays = 7
    }));

    [Fact]
    [Trait("Category", "positive")]
    public async Task LoginAsync_stores_only_the_hash_of_the_refresh_token()
    {
        await AddUserAsync();

        var session = await LoginAsync(Password);

        var stored = await SingleTokenAsync();
        Assert.NotEqual(session.RefreshToken, stored.Token);
        Assert.Equal(_tokens.HashRefreshToken(session.RefreshToken), stored.Token);
        Assert.False(stored.Used);
        Assert.False(stored.Revoked);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task LoginAsync_rejects_an_unknown_user_the_same_way_as_a_wrong_password()
    {
        await AddUserAsync();

        var unknown = await Assert.ThrowsAsync<AppException>(() =>
            CreateService().LoginAsync(new LoginRequest("ghost", Password), default));
        var wrongPassword = await Assert.ThrowsAsync<AppException>(() => LoginAsync("Wrong123"));

        Assert.Equal(401, unknown.StatusCode);
        Assert.Equal(unknown.Message, wrongPassword.Message);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    public async Task LoginAsync_locks_the_account_after_five_failed_attempts()
    {
        var user = await AddUserAsync();

        for (var attempt = 0; attempt < 4; attempt++)
            await Assert.ThrowsAsync<AppException>(() => LoginAsync("Wrong123"));
        Assert.Null((await LoadUserAsync(user.Id)).LockoutUntil);

        await Assert.ThrowsAsync<AppException>(() => LoginAsync("Wrong123"));
        var locked = await Assert.ThrowsAsync<AppException>(() => LoginAsync(Password));

        Assert.Equal(401, locked.StatusCode);
        Assert.True((await LoadUserAsync(user.Id)).LockoutUntil > DateTime.UtcNow);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task LoginAsync_resets_the_failed_attempts_after_a_successful_login()
    {
        var user = await AddUserAsync();
        for (var attempt = 0; attempt < 4; attempt++)
            await Assert.ThrowsAsync<AppException>(() => LoginAsync("Wrong123"));

        await LoginAsync(Password);

        Assert.Equal(0, (await LoadUserAsync(user.Id)).FailedLoginCount);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task LoginAsync_rejects_a_blocked_user_with_the_right_password()
    {
        await AddUserAsync(blocked: true);

        var exception = await Assert.ThrowsAsync<AppException>(() => LoginAsync(Password));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task LoginAsync_rejects_a_user_whose_role_is_inactive()
    {
        var user = await AddUserAsync();
        await using (var db = _db.NewContext())
            await db.Roles.Where(r => r.Id == user.RoleId).ExecuteUpdateAsync(s => s.SetProperty(r => r.Active, false));

        var exception = await Assert.ThrowsAsync<AppException>(() => LoginAsync(Password));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task RefreshAsync_rotates_the_token_within_the_same_family()
    {
        await AddUserAsync();
        var session = await LoginAsync(Password);

        var refreshed = await RefreshAsync(session.RefreshToken);

        Assert.NotEqual(session.RefreshToken, refreshed.RefreshToken);
        var tokens = await AllTokensAsync();
        Assert.Equal(2, tokens.Count);
        Assert.Single(tokens.Select(t => t.FamilyId).Distinct());
        Assert.True(tokens.Single(t => t.Token == _tokens.HashRefreshToken(session.RefreshToken)).Used);
        Assert.False(tokens.Single(t => t.Token == _tokens.HashRefreshToken(refreshed.RefreshToken)).Used);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Reusing_a_rotated_refresh_token_revokes_the_whole_family()
    {
        await AddUserAsync();
        var session = await LoginAsync(Password);
        var refreshed = await RefreshAsync(session.RefreshToken);

        var reuse = await Assert.ThrowsAsync<AppException>(() => RefreshAsync(session.RefreshToken));
        var legitimate = await Assert.ThrowsAsync<AppException>(() => RefreshAsync(refreshed.RefreshToken));

        Assert.Equal(401, reuse.StatusCode);
        Assert.Equal(401, legitimate.StatusCode);
        Assert.All(await AllTokensAsync(), token => Assert.True(token.Revoked));
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    public async Task RefreshAsync_rejects_an_expired_token_without_revoking_it()
    {
        var user = await AddUserAsync();
        const string raw = "expired-refresh-token";
        await using (var db = _db.NewContext())
        {
            db.RefreshTokens.Add(new RefreshToken
            {
                UserId = user.Id,
                Token = _tokens.HashRefreshToken(raw),
                FamilyId = Guid.NewGuid(),
                ExpiresAt = DateTime.UtcNow.AddSeconds(-1)
            });
            await db.SaveChangesAsync();
        }

        var exception = await Assert.ThrowsAsync<AppException>(() => RefreshAsync(raw));

        Assert.Equal(401, exception.StatusCode);
        Assert.Contains("expirado", exception.Message);
        Assert.False((await SingleTokenAsync()).Revoked);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task RefreshAsync_rejects_an_unknown_token()
    {
        var exception = await Assert.ThrowsAsync<AppException>(() => RefreshAsync("not-a-real-token"));

        Assert.Equal(401, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task RefreshAsync_rejects_a_user_blocked_after_logging_in()
    {
        var user = await AddUserAsync();
        var session = await LoginAsync(Password);
        await using (var db = _db.NewContext())
            await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Blocked, true));

        var exception = await Assert.ThrowsAsync<AppException>(() => RefreshAsync(session.RefreshToken));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task LogoutAsync_revokes_the_whole_family()
    {
        await AddUserAsync();
        var session = await LoginAsync(Password);
        var refreshed = await RefreshAsync(session.RefreshToken);

        await CreateService().LogoutAsync(new LogoutRequest(refreshed.RefreshToken), default);

        Assert.All(await AllTokensAsync(), token => Assert.True(token.Revoked));
        await Assert.ThrowsAsync<AppException>(() => RefreshAsync(refreshed.RefreshToken));
    }

    private async Task<User> AddUserAsync(bool blocked = false)
    {
        var role = await _db.AddRoleAsync(RoleNames.User, RoleLevels.User);
        return await _db.AddUserAsync("ana", role, Password, blocked);
    }

    private AuthService CreateService()
    {
        var context = _db.NewContext();
        _contexts.Add(context);
        return new AuthService(context, context, new FakePasswordHasher(), _tokens);
    }

    private Task<AuthResponse> LoginAsync(string password) =>
        CreateService().LoginAsync(new LoginRequest("ana", password), default);

    private Task<AuthResponse> RefreshAsync(string refreshToken) =>
        CreateService().RefreshAsync(new RefreshRequest(refreshToken), default);

    private async Task<User> LoadUserAsync(long id)
    {
        await using var db = _db.NewContext();
        return await db.Users.SingleAsync(u => u.Id == id);
    }

    private async Task<List<RefreshToken>> AllTokensAsync()
    {
        await using var db = _db.NewContext();
        return await db.RefreshTokens.ToListAsync();
    }

    private async Task<RefreshToken> SingleTokenAsync() => Assert.Single(await AllTokensAsync());

    public void Dispose()
    {
        foreach (var context in _contexts)
            context.Dispose();
        _db.Dispose();
    }
}
