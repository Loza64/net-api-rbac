using Module.Application.Contracts.Auth;
using Module.Application.Contracts.Profile;
using Module.Test.Support;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Module.Test.Integration;

public sealed record TestSession(string Token, string RefreshToken, ProfileResponse Data);

public abstract class ModuleApiTestBase : IDisposable
{
    protected const string RefreshCookieName = "rbac_refresh";

    protected ModuleApiTestBase()
    {
        Factory = new ModuleApiFactory();
        Client = Factory.CreateClient();
    }

    protected ModuleApiFactory Factory { get; }
    protected HttpClient Client { get; }

    protected async Task<TestSession> RegisterAsync(RegisterRequest request)
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/signup", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadSessionAsync(response);
    }

    protected async Task<TestSession> LoginAsSuperAdminAsync()
    {
        using var response = await Client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest("superadmin", "TestAdmin123!"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var session = await ReadSessionAsync(response);
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        return session;
    }

    protected static async Task<TestSession> ReadSessionAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(body);

        var refreshToken = GetRefreshCookie(response);
        Assert.False(string.IsNullOrWhiteSpace(refreshToken), "La respuesta no incluyó la cookie del refresh token.");
        return new TestSession(body.Token, refreshToken!, body.Data);
    }

    protected static async Task<(string Token, string RefreshToken)> ReadRefreshAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<AccessTokenResponse>();
        Assert.NotNull(body);

        var refreshToken = GetRefreshCookie(response);
        Assert.False(string.IsNullOrWhiteSpace(refreshToken), "La respuesta no incluyó la cookie del refresh token.");
        return (body.Token, refreshToken!);
    }

    protected static string? GetRefreshCookie(HttpResponseMessage response) =>
        GetRefreshCookieHeader(response)?.Split(';')[0][(RefreshCookieName.Length + 1)..];

    protected static string? GetRefreshCookieHeader(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.LastOrDefault(value => value.StartsWith($"{RefreshCookieName}=", StringComparison.Ordinal))
            : null;

    protected Task<HttpResponseMessage> PostWithRefreshCookieAsync(string path, string? refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (refreshToken is not null)
            request.Headers.Add("Cookie", $"{RefreshCookieName}={refreshToken}");
        return Client.SendAsync(request);
    }

    protected static async Task<string> ReadErrorWithoutTraceIdAsync(HttpResponseMessage response)
    {
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        body.Remove("traceId");
        return body.ToJsonString();
    }

    protected static RegisterRequest CreateRegistration(
        string name = "Integration", string surname = "User") =>
        new(
            $"user-{Guid.NewGuid():N}"[..20],
            $"{Guid.NewGuid():N}@example.com",
            "StrongPassword123",
            name,
            surname);

    public void Dispose()
    {
        Client.Dispose();
        Factory.Dispose();
    }
}
