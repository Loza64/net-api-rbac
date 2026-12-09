using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Module.Application.Abstractions;
using Module.Infrastructure.Auth;
using Module.Infrastructure.Jobs;
using Module.Infrastructure.Media;
using Module.Infrastructure.Persistence;
using Module.Infrastructure.Persistence.Seeding;
using Module.Infrastructure.Resilience;
using Oracle.EntityFrameworkCore.Infrastructure;

namespace Module.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<SuperAdminSettings>()
            .Bind(configuration.GetSection(SuperAdminSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddMemoryCache();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();

        services.AddDbContext<AppDbContext>(options => options
            .UseOracle(configuration.GetConnectionString("Default"),
                oracle => oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19))
            .UseUpperSnakeCaseNamingConvention());
        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IUploadUsage, EfUploadUsage>();

        services.AddOptions<CloudinarySettings>()
            .Bind(configuration.GetSection(CloudinarySettings.SectionName));
        services.AddOptions<CircuitBreakerSettings>()
            .Bind(configuration.GetSection(CircuitBreakerSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<OrphanUploadsCleanupSettings>()
            .Bind(configuration.GetSection(OrphanUploadsCleanupSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<RefreshTokensCleanupSettings>()
            .Bind(configuration.GetSection(RefreshTokensCleanupSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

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
