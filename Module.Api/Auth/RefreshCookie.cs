using Microsoft.Extensions.Options;
using Module.Infrastructure.Auth;
using System.ComponentModel.DataAnnotations;

namespace Module.Api.Auth;

public sealed class RefreshCookieSettings
{
    public const string SectionName = "Auth:RefreshCookie";

    [Required] public string Name { get; set; } = "rbac_refresh";

    [Required] public string Path { get; set; } = "/api/auth";

    public bool Secure { get; set; } = true;

    public SameSiteMode SameSite { get; set; } = SameSiteMode.Strict;
}

public sealed class RefreshCookie(
    IOptions<RefreshCookieSettings> cookieOptions,
    IOptions<JwtSettings> jwtOptions,
    TimeProvider timeProvider)
{
    private readonly RefreshCookieSettings _settings = cookieOptions.Value;

    public string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(_settings.Name, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : null;

    public void Write(HttpResponse response, string refreshToken) =>
        response.Cookies.Append(_settings.Name, refreshToken,
            CreateOptions(timeProvider.GetUtcNow().AddDays(jwtOptions.Value.RefreshTokenDays)));

    public void Delete(HttpResponse response) =>
        response.Cookies.Delete(_settings.Name, CreateOptions(expires: null));

    private CookieOptions CreateOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = _settings.Secure,
        SameSite = _settings.SameSite,
        Path = _settings.Path,
        Expires = expires,
        IsEssential = true
    };
}
