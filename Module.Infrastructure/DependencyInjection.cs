using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Module.Application.Abstractions;
using Module.Infrastructure.Auth;
using Module.Infrastructure.Configuration;
using Module.Infrastructure.Jobs;
using Module.Infrastructure.Media;
using Module.Infrastructure.Persistence;
using Module.Infrastructure.Persistence.Seeding;
using Module.Infrastructure.Resilience;

namespace Module.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtSettings>()
            .BindRequired(configuration, JwtSettings.SectionName);
        services.AddOptions<SuperAdminSettings>()
            .BindRequired(configuration, SuperAdminSettings.SectionName);

        services.AddMemoryCache();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();

        services.AddDbContext<AppDbContext>(options => options
            .UseOracle(configuration.GetRequiredValue("ConnectionStrings:Default"),
                oracle => oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19))
            .UseUpperSnakeCaseNamingConvention());
        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IUploadUsage, EfUploadUsage>();

        services.AddOptions<CloudinarySettings>()
            .BindRequired(configuration, CloudinarySettings.SectionName);
        services.AddOptions<CircuitBreakerSettings>()
            .BindRequired(configuration, CircuitBreakerSettings.SectionName);
        services.AddOptions<OrphanUploadsCleanupSettings>()
            .BindRequired(configuration, OrphanUploadsCleanupSettings.SectionName);
        services.AddOptions<RefreshTokensCleanupSettings>()
            .BindRequired(configuration, RefreshTokensCleanupSettings.SectionName);

        services.AddSingleton(provider =>
        {
            var registry = ActivatorUtilities.CreateInstance<CircuitBreakerRegistry>(provider);
            var breakerSettings = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<CircuitBreakerSettings>>().Value;
            registry.Get(CloudinaryMediaStorage.UploadBreaker, breakerSettings.UploadTimeoutMs);
            registry.Get(CloudinaryMediaStorage.DestroyBreaker);
            return registry;
        });
        services.AddSingleton<IMediaStorage, CloudinaryMediaStorage>();
        services.AddSingleton<IImagePlaceholderGenerator>(new SkiaImagePlaceholderGenerator());
        services.TryAddSingleton(TimeProvider.System);
        services.AddHostedService<OrphanUploadsCleanupJob>();
        services.AddHostedService<RefreshTokensCleanupJob>();

        return services;
    }
}
