using Module.Infrastructure.Configuration;

namespace Module.Api.Infrastructure;

public static class CorsPolicies
{
    public const string Default = "CorsPolicy";

    public static IServiceCollection AddCorsPolicy(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = configuration.GetRequiredValues("Cors:AllowedOrigins");

        return services.AddCors(options =>
            options.AddPolicy(Default, policy =>
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials()));
    }
}
