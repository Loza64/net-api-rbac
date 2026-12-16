using Module.Application.Contracts.Auth;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Module.Test.Integration;

[Trait("Category", "integration")]
public class ErrorResponsesApiTests : ModuleApiTestBase
{
    [Fact]
    [Trait("Category", "negative")]
    public async Task Missing_token_returns_json_unauthorized()
    {
        using var response = await Client.GetAsync("/api/users");

        await AssertErrorAsync(response, HttpStatusCode.Unauthorized, "Debes iniciar sesión.");
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Invalid_token_returns_json_unauthorized()
    {
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");

        using var response = await Client.GetAsync("/api/users");

        await AssertErrorAsync(response, HttpStatusCode.Unauthorized, "Token inválido.");
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Missing_permission_returns_json_forbidden_naming_the_permission()
    {
        var user = await RegisterAsync(CreateRegistration());
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.Token);

        using var response = await Client.GetAsync("/api/users");

        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "No tienes el permiso requerido: users.read.");
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Unknown_route_returns_json_not_found()
    {
        await LoginAsSuperAdminAsync();

        using var response = await Client.GetAsync("/api/does-not-exist");

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "El recurso solicitado no existe.");
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Wrong_method_returns_json_method_not_allowed()
    {
        await LoginAsSuperAdminAsync();

        using var response = await Client.DeleteAsync("/api/auth/login");

        await AssertErrorAsync(response, HttpStatusCode.MethodNotAllowed, "Método HTTP no permitido para este recurso.");
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Unsupported_content_type_returns_json()
    {
        await LoginAsSuperAdminAsync();

        using var response = await Client.PostAsync("/api/roles",
            new StringContent("name=Support", Encoding.UTF8, "text/plain"));

        await AssertErrorAsync(response, HttpStatusCode.UnsupportedMediaType, "Tipo de contenido no soportado.");
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Rate_limit_returns_json_too_many_requests()
    {
        HttpResponseMessage? last = null;
        for (var i = 0; i < 11; i++)
        {
            last?.Dispose();
            last = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody", "WrongPassword123"));
        }

        await AssertErrorAsync(last!, HttpStatusCode.TooManyRequests,
            "Demasiadas solicitudes. Intenta de nuevo en un momento.");
        last!.Dispose();
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Session_refresh_has_its_own_rate_limit_separate_from_login()
    {
        for (var i = 0; i < 12; i++)
        {
            using var refresh = await PostWithRefreshCookieAsync("/api/auth/refresh", refreshToken: null);
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }

        using var login = await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest("superadmin", "TestAdmin123!"));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string message)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)status, body.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(message, body.RootElement.GetProperty("message").GetString());
        Assert.False(body.RootElement.TryGetProperty("detail", out _));
    }
}
