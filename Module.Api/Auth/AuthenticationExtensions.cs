using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Module.Api.Infrastructure;
using Module.Infrastructure.Auth;
using Module.Infrastructure.Configuration;
using System.Text;

namespace Module.Api.Auth;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetRequired<JwtSettings>(JwtSettings.SectionName);

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = CreateValidationParameters(jwt);
                options.Events = new JwtBearerEvents { OnChallenge = WriteUnauthorizedAsync };
            });

        return services;
    }

    public static IServiceCollection AddRefreshCookie(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RefreshCookieSettings>()
            .BindRequired(configuration, RefreshCookieSettings.SectionName);
        services.AddSingleton<RefreshCookie>();
        return services;
    }

    private static TokenValidationParameters CreateValidationParameters(JwtSettings jwt) => new()
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = "sub",
        RoleClaimType = "role"
    };

    private static Task WriteUnauthorizedAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        var hasToken = !string.IsNullOrWhiteSpace(context.Request.Headers.Authorization);
        var message = context.AuthenticateFailure switch
        {
            SecurityTokenExpiredException => "La sesión expiró. Renueva el token.",
            not null => "Token inválido.",
            _ when hasToken => "Token inválido.",
            _ => "Debes iniciar sesión."
        };
        context.Response.Headers.WWWAuthenticate = hasToken ? "Bearer error=\"invalid_token\"" : "Bearer";
        return ErrorResponseWriter.WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized, message);
    }
}
