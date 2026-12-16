using Module.Application.Contracts.Auth;
using Module.Application.Contracts.Profile;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Module.Test.Integration;

[Trait("Category", "integration")]
public class AuthenticationApiTests : ModuleApiTestBase
{
    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "critical-path")]
    [Trait("Category", "end-to-end")]
    [Trait("Category", "security")]
    public async Task Signup_profile_refresh_and_logout_work_end_to_end()
    {
        var registration = CreateRegistration();

        var auth = await RegisterAsync(registration);

        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.False(string.IsNullOrWhiteSpace(auth.RefreshToken));

        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        var profileResponse = await Client.GetAsync("/api/auth/profile");

        Assert.True(profileResponse.IsSuccessStatusCode,
            $"Profile request returned {(int)profileResponse.StatusCode}: {profileResponse.Headers.WwwAuthenticate}");
        var profile = await profileResponse.Content.ReadFromJsonAsync<ProfileResponse>();
        Assert.Equal(registration.Username, profile!.Username);

        var profileUpdate = await Client.PatchAsJsonAsync("/api/auth/profile",
            new UpdateProfileRequest(registration.Username, "Updated", "Profile", registration.Email));
        var changePassword = await Client.PatchAsJsonAsync("/api/auth/profile/password",
            new ChangePasswordRequest("StrongPassword123", "NewPassword123", "NewPassword123"));

        Assert.Equal(HttpStatusCode.OK, profileUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, changePassword.StatusCode);

        using var refreshResponse = await PostWithRefreshCookieAsync("/api/auth/refresh", auth.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);

        using var loginResponse = await Client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(registration.Username, "NewPassword123"));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var refreshed = await ReadSessionAsync(loginResponse);

        using var refreshAfterLogin = await PostWithRefreshCookieAsync("/api/auth/refresh", refreshed.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, refreshAfterLogin.StatusCode);
        Assert.DoesNotContain("\"data\"", await refreshAfterLogin.Content.ReadAsStringAsync());
        var rotated = await ReadRefreshAsync(refreshAfterLogin);
        Assert.False(string.IsNullOrWhiteSpace(rotated.Token));

        using var logout = await PostWithRefreshCookieAsync("/api/auth/logout", rotated.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        using var reused = await PostWithRefreshCookieAsync("/api/auth/refresh", rotated.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
    }

    [Fact]
    [Trait("Category", "security")]
    public async Task Refresh_token_travels_only_in_an_http_only_cookie()
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/signup", CreateRegistration());
        var body = await response.Content.ReadAsStringAsync();
        var cookie = GetRefreshCookieHeader(response)?.ToLowerInvariant();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.DoesNotContain("refreshToken", body, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/api/auth", cookie);
        Assert.Contains("expires=", cookie);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Refresh_without_cookie_is_rejected_and_logout_clears_the_cookie()
    {
        using var refresh = await PostWithRefreshCookieAsync("/api/auth/refresh", refreshToken: null);
        using var logout = await PostWithRefreshCookieAsync("/api/auth/logout", refreshToken: null);
        var cleared = GetRefreshCookieHeader(logout)?.ToLowerInvariant();

        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.NotNull(cleared);
        Assert.Contains("expires=thu, 01 jan 1970", cleared);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Failed_refresh_clears_the_cookie()
    {
        using var response = await PostWithRefreshCookieAsync("/api/auth/refresh", "not-a-real-token");
        var cleared = GetRefreshCookieHeader(response)?.ToLowerInvariant();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotNull(cleared);
        Assert.Contains("expires=thu, 01 jan 1970", cleared);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Invalid_signup_is_rejected_and_protected_endpoint_requires_authentication()
    {
        var invalidRequest = new RegisterRequest("x", "bad-email", "weak", "", "");

        var invalidSignup = await Client.PostAsJsonAsync("/api/auth/signup", invalidRequest);
        var protectedRequest = await Client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.BadRequest, invalidSignup.StatusCode);
        using var validationResponse = await invalidSignup.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(validationResponse);
        var responseBody = validationResponse.RootElement;
        Assert.Equal((int)HttpStatusCode.BadRequest, responseBody.GetProperty("status").GetInt32());
        var validationMessages = responseBody.GetProperty("message");
        Assert.Equal(JsonValueKind.Object, validationMessages.ValueKind);
        var passwordMessages = validationMessages.GetProperty("password");
        Assert.Equal(JsonValueKind.Array, passwordMessages.ValueKind);
        Assert.True(passwordMessages.GetArrayLength() > 1);
        Assert.Equal(JsonValueKind.String, validationMessages.GetProperty("name").ValueKind);
        Assert.Equal(HttpStatusCode.Unauthorized, protectedRequest.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Login_rejects_invalid_password_and_signup_rejects_duplicate_email()
    {
        var registration = CreateRegistration();
        await RegisterAsync(registration);

        var invalidLogin = await Client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(registration.Username, "WrongPassword123"));
        var duplicateSignup = await Client.PostAsJsonAsync("/api/auth/signup", registration);

        Assert.Equal(HttpStatusCode.Unauthorized, invalidLogin.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicateSignup.StatusCode);
    }
}
