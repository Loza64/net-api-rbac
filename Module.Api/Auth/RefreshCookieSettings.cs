using System.ComponentModel.DataAnnotations;

namespace Module.Api.Auth;

public sealed class RefreshCookieSettings
{
    public const string SectionName = "Auth:RefreshCookie";

    [Required] public string Name { get; set; } = default!;

    [Required] public string Path { get; set; } = default!;

    public bool Secure { get; set; }

    public SameSiteMode SameSite { get; set; }
}
