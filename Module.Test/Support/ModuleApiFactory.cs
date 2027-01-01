using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Module.Application.Abstractions;
using Module.Infrastructure.Auth;
using Module.Infrastructure.Persistence;
using System.Text;

namespace Module.Test.Support;

public sealed class ModuleApiFactory : WebApplicationFactory<Program>
{
    private const string JwtKey = "Module.Test.Signing.Key.Must.Have.At.Least.32.Characters";
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public FakeMediaStorage MediaStorage { get; } = new();

    public ModuleApiFactory()
    {
        ClientOptions.HandleCookies = false;
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .UseUpperSnakeCaseNamingConvention()
            .Options;

        using var db = new AppDbContext(options);
        db.Database.EnsureCreated();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var settings = TestSettings();
        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings));

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            services.AddDbContext<AppDbContext>(options => options
                .UseSqlite(_connection)
                .UseUpperSnakeCaseNamingConvention());
            services.RemoveAll<IMediaStorage>();
            services.AddSingleton<IMediaStorage>(MediaStorage);
            services.PostConfigure<JwtSettings>(options =>
            {
                options.Issuer = "module-test";
                options.Audience = "module-test-client";
                options.Key = JwtKey;
                options.AccessTokenMinutes = 15;
                options.RefreshTokenDays = 7;
            });
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.TokenValidationParameters.ValidIssuer = "module-test";
                options.TokenValidationParameters.ValidAudience = "module-test-client";
                options.TokenValidationParameters.IssuerSigningKey =
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtKey));
            });
        });
    }

    private Dictionary<string, string?> TestSettings() => new()
    {
        ["ConnectionStrings:Default"] = _connection.ConnectionString,
        ["Jwt:Issuer"] = "module-test",
        ["Jwt:Audience"] = "module-test-client",
        ["Jwt:Key"] = JwtKey,
        ["Jwt:AccessTokenMinutes"] = "15",
        ["Jwt:RefreshTokenDays"] = "7",
        ["SuperAdmin:Email"] = "superadmin@module.test",
        ["SuperAdmin:Username"] = "superadmin",
        ["SuperAdmin:Password"] = "TestAdmin123!",
        ["SuperAdmin:Name"] = "Test",
        ["SuperAdmin:Surname"] = "Admin",
        ["Cors:AllowedOrigins:0"] = "http://localhost:5173",
        ["ForwardedHeaders:KnownNetworks:0"] = "172.30.0.0/16",
        ["Auth:RefreshCookie:Name"] = "rbac_refresh",
        ["Auth:RefreshCookie:Path"] = "/api/auth",
        ["Auth:RefreshCookie:Secure"] = "true",
        ["Auth:RefreshCookie:SameSite"] = "Strict",
        ["Cloudinary:CloudName"] = "test-cloud",
        ["Cloudinary:ApiKey"] = "test-key",
        ["Cloudinary:ApiSecret"] = "test-secret",
        ["Cloudinary:Folder"] = "module-test",
        ["Polly:CircuitBreakerFailureRatio"] = "0.5",
        ["Polly:CircuitBreakerMinimumThroughput"] = "5",
        ["Polly:CircuitBreakerSamplingDurationMs"] = "10000",
        ["Polly:CircuitBreakerBreakDurationMs"] = "15000",
        ["Polly:TimeoutUploadMs"] = "90000",
        ["Polly:TimeoutDestroyMs"] = "8000",
        ["Polly:RetryDestroyMaxAttempts"] = "2",
        ["Polly:RetryDelayMs"] = "500",
        ["Jobs:OrphanUploadsCleanup:Enabled"] = "false",
        ["Jobs:OrphanUploadsCleanup:Cron"] = "*/15 * * * *",
        ["Jobs:OrphanUploadsCleanup:MinAgeMinutes"] = "30",
        ["Jobs:RefreshTokensCleanup:Enabled"] = "false",
        ["Jobs:RefreshTokensCleanup:Cron"] = "17 3 * * *"
    };

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }
}
