using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Module.Infrastructure.Auth;
using Module.Infrastructure.Configuration;
using Module.Infrastructure.Resilience;

namespace Module.Test.Unit;

public class RequiredConfigurationTests
{
    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    [Trait("Category", "negative")]
    public void Lists_every_missing_key_of_a_section()
    {
        var configuration = Configuration(new() { ["Jwt:Issuer"] = "rbac-api" });

        var error = Assert.Throws<InvalidOperationException>(() =>
            configuration.GetRequired<JwtSettings>(JwtSettings.SectionName));

        Assert.Contains("Jwt:Audience", error.Message);
        Assert.Contains("Jwt:Key", error.Message);
        Assert.Contains("Jwt:AccessTokenMinutes", error.Message);
        Assert.Contains("Jwt:RefreshTokenDays", error.Message);
        Assert.DoesNotContain("Jwt:Issuer", error.Message);
        Assert.Contains("JWT__AUDIENCE", error.Message);
    }

    [Fact]
    [Trait("Category", "negative")]
    public void Options_fail_validation_when_a_value_type_key_is_missing()
    {
        var configuration = Configuration(new()
        {
            ["CircuitBreaker:UploadTimeoutMs"] = "90000",
            ["CircuitBreaker:ErrorThresholdPercentage"] = "50",
            ["CircuitBreaker:ResetTimeoutMs"] = "15000",
            ["CircuitBreaker:VolumeThreshold"] = "5",
            ["CircuitBreaker:SamplingDurationMs"] = "10000"
        });
        var services = new ServiceCollection();
        services.AddOptions<CircuitBreakerSettings>()
            .BindRequired(configuration, CircuitBreakerSettings.SectionName);
        using var provider = services.BuildServiceProvider();

        var error = Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<CircuitBreakerSettings>>().Value);

        Assert.Contains("CircuitBreaker:TimeoutMs", error.Message);
    }

    [Fact]
    [Trait("Category", "positive")]
    public void Binds_a_complete_section()
    {
        var configuration = Configuration(new()
        {
            ["Jwt:Issuer"] = "rbac-api",
            ["Jwt:Audience"] = "rbac-clients",
            ["Jwt:Key"] = "Unit.Test.Signing.Key.Must.Have.At.Least.32.Characters",
            ["Jwt:AccessTokenMinutes"] = "15",
            ["Jwt:RefreshTokenDays"] = "7"
        });

        var settings = configuration.GetRequired<JwtSettings>(JwtSettings.SectionName);

        Assert.Equal(15, settings.AccessTokenMinutes);
        Assert.Equal(7, settings.RefreshTokenDays);
    }

    [Fact]
    [Trait("Category", "negative")]
    public void Lists_and_single_values_are_required()
    {
        var configuration = Configuration(new());

        var list = Assert.Throws<InvalidOperationException>(() =>
            configuration.GetRequiredValues("Cors:AllowedOrigins"));
        var value = Assert.Throws<InvalidOperationException>(() =>
            configuration.GetRequiredValue("ConnectionStrings:Default"));

        Assert.Contains("Cors:AllowedOrigins:0", list.Message);
        Assert.Contains("CONNECTIONSTRINGS__DEFAULT", value.Message);
    }
}
