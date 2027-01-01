using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;

namespace Module.Infrastructure.Resilience;

public static class PollyPipelines
{
    public const string CloudinaryUpload = "cloudinary.upload";
    public const string CloudinaryDestroy = "cloudinary.destroy";

    public static IServiceCollection AddPollyPipelines(this IServiceCollection services, PollyCircuitStates circuits)
    {
        var uploadCircuit = circuits.Track(CloudinaryUpload);
        var destroyCircuit = circuits.Track(CloudinaryDestroy);

        services.AddResiliencePipeline(CloudinaryUpload, (builder, context) =>
        {
            var settings = context.ServiceProvider.GetRequiredService<IOptions<PollySettings>>().Value;
            builder
                .AddCircuitBreaker(CircuitBreakerOptions(settings, uploadCircuit))
                .AddTimeout(TimeSpan.FromMilliseconds(settings.TimeoutUploadMs));
        });

        services.AddResiliencePipeline(CloudinaryDestroy, (builder, context) =>
        {
            var settings = context.ServiceProvider.GetRequiredService<IOptions<PollySettings>>().Value;
            if (settings.RetryDestroyMaxAttempts > 0)
                builder.AddRetry(RetryOptions(settings));
            builder
                .AddCircuitBreaker(CircuitBreakerOptions(settings, destroyCircuit))
                .AddTimeout(TimeSpan.FromMilliseconds(settings.TimeoutDestroyMs));
        });

        return services;
    }

    private static CircuitBreakerStrategyOptions CircuitBreakerOptions(PollySettings settings, CircuitBreakerStateProvider state) => new()
    {
        FailureRatio = settings.CircuitBreakerFailureRatio,
        MinimumThroughput = settings.CircuitBreakerMinimumThroughput,
        SamplingDuration = TimeSpan.FromMilliseconds(settings.CircuitBreakerSamplingDurationMs),
        BreakDuration = TimeSpan.FromMilliseconds(settings.CircuitBreakerBreakDurationMs),
        StateProvider = state,
        ShouldHandle = args => ValueTask.FromResult(PollyFailures.CountsAsFailure(args.Outcome.Exception))
    };

    private static RetryStrategyOptions RetryOptions(PollySettings settings) => new()
    {
        MaxRetryAttempts = settings.RetryDestroyMaxAttempts,
        Delay = TimeSpan.FromMilliseconds(settings.RetryDelayMs),
        BackoffType = DelayBackoffType.Exponential,
        UseJitter = true,
        ShouldHandle = args => ValueTask.FromResult(PollyFailures.CountsAsFailure(args.Outcome.Exception))
    };
}
