using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Module.Application.Common;
using Module.Infrastructure.Resilience;
using Polly;
using Polly.CircuitBreaker;
using Polly.Registry;
using Polly.Timeout;
using System.Diagnostics;

namespace Module.Test.Unit.Resilience;

public class PollyPipelinesTests
{
    [Fact]
    [Trait("Category", "positive")]
    public void Both_circuits_are_reported_as_closed_before_any_call()
    {
        using var polly = PollySetup.Create();

        var status = polly.Circuits.GetStatus();

        Assert.Equal(new[] { PollyPipelines.CloudinaryDestroy, PollyPipelines.CloudinaryUpload }, status.Select(s => s.Pipeline));
        Assert.All(status, s => Assert.Equal("closed", s.State));
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Server_failures_open_the_upload_circuit_and_the_next_call_is_rejected_without_running()
    {
        using var polly = PollySetup.Create();
        var upload = polly.Pipeline(PollyPipelines.CloudinaryUpload);
        var calls = 0;
        ValueTask<int> Failing(CancellationToken _)
        {
            calls++;
            throw new InvalidOperationException("Cloudinary respondió 500");
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => upload.ExecuteAsync<int>(Failing).AsTask());
        await Assert.ThrowsAsync<InvalidOperationException>(() => upload.ExecuteAsync<int>(Failing).AsTask());
        await Assert.ThrowsAsync<BrokenCircuitException>(() => upload.ExecuteAsync<int>(Failing).AsTask());

        Assert.Equal(2, calls);
        Assert.Equal("open", polly.StateOf(PollyPipelines.CloudinaryUpload));
    }

    [Fact]
    [Trait("Category", "boundary")]
    public async Task Client_errors_do_not_open_the_circuit()
    {
        using var polly = PollySetup.Create();
        var upload = polly.Pipeline(PollyPipelines.CloudinaryUpload);

        for (var attempt = 0; attempt < 3; attempt++)
            await Assert.ThrowsAsync<AppException>(() =>
                upload.ExecuteAsync<int>(_ => throw AppException.BadRequest("Archivo inválido.")).AsTask());

        Assert.Equal("closed", polly.StateOf(PollyPipelines.CloudinaryUpload));
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Destroy_retries_a_server_failure_and_recovers()
    {
        using var polly = PollySetup.Create(minimumThroughput: 100);
        var destroy = polly.Pipeline(PollyPipelines.CloudinaryDestroy);
        var calls = 0;

        await destroy.ExecuteAsync(_ =>
        {
            calls++;
            if (calls == 1) throw new InvalidOperationException("Cloudinary respondió 503");
            return ValueTask.CompletedTask;
        });

        Assert.Equal(2, calls);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Destroy_gives_up_after_the_configured_retries()
    {
        using var polly = PollySetup.Create(minimumThroughput: 100, destroyRetries: 2);
        var destroy = polly.Pipeline(PollyPipelines.CloudinaryDestroy);
        var calls = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() => destroy.ExecuteAsync(_ =>
        {
            calls++;
            throw new InvalidOperationException("Cloudinary respondió 500");
        }).AsTask());

        Assert.Equal(3, calls);
    }

    [Fact]
    [Trait("Category", "boundary")]
    public async Task Uploads_are_never_retried()
    {
        using var polly = PollySetup.Create(minimumThroughput: 100);
        var upload = polly.Pipeline(PollyPipelines.CloudinaryUpload);
        var calls = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() => upload.ExecuteAsync<int>(_ =>
        {
            calls++;
            throw new InvalidOperationException("Cloudinary respondió 500");
        }).AsTask());

        Assert.Equal(1, calls);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task A_call_that_ignores_the_token_is_cut_by_the_timeout_when_wrapped_with_WaitAsync()
    {
        using var polly = PollySetup.Create(timeoutDestroyMs: 100, destroyRetries: 0);
        var destroy = polly.Pipeline(PollyPipelines.CloudinaryDestroy);
        var stopwatch = Stopwatch.StartNew();

        await Assert.ThrowsAsync<TimeoutRejectedException>(() => destroy.ExecuteAsync(token =>
            new ValueTask(Task.Delay(TimeSpan.FromSeconds(30)).WaitAsync(token))).AsTask());

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    [Trait("Category", "boundary")]
    public async Task A_request_cancelled_by_the_user_is_not_retried()
    {
        using var polly = PollySetup.Create(minimumThroughput: 100, destroyRetries: 2);
        var destroy = polly.Pipeline(PollyPipelines.CloudinaryDestroy);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var calls = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => destroy.ExecuteAsync(token =>
        {
            calls++;
            return new ValueTask(Task.Delay(TimeSpan.FromSeconds(30), token));
        }, cancelled.Token).AsTask());

        Assert.True(calls <= 1);
    }

    [Fact]
    [Trait("Category", "negative")]
    public void A_pipeline_cannot_track_two_circuit_breakers()
    {
        var circuits = new PollyCircuitStates();
        circuits.Track("payments");

        Assert.Throws<InvalidOperationException>(() => circuits.Track("payments"));
    }

    private sealed class PollySetup : IDisposable
    {
        private readonly ServiceProvider _provider;

        private PollySetup(ServiceProvider provider, PollyCircuitStates circuits)
        {
            _provider = provider;
            Circuits = circuits;
        }

        public PollyCircuitStates Circuits { get; }

        public static PollySetup Create(int minimumThroughput = 2, int destroyRetries = 1, int timeoutDestroyMs = 8000)
        {
            var settings = new PollySettings
            {
                CircuitBreakerFailureRatio = 0.5,
                CircuitBreakerMinimumThroughput = minimumThroughput,
                CircuitBreakerSamplingDurationMs = 10_000,
                CircuitBreakerBreakDurationMs = 30_000,
                TimeoutUploadMs = 90_000,
                TimeoutDestroyMs = timeoutDestroyMs,
                RetryDestroyMaxAttempts = destroyRetries,
                RetryDelayMs = 0
            };

            var circuits = new PollyCircuitStates();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(Options.Create(settings));
            services.AddSingleton(circuits);
            services.AddPollyPipelines(circuits);
            return new PollySetup(services.BuildServiceProvider(), circuits);
        }

        public ResiliencePipeline Pipeline(string name) =>
            _provider.GetRequiredService<ResiliencePipelineProvider<string>>().GetPipeline(name);

        public string StateOf(string name) => Circuits.GetStatus().Single(s => s.Pipeline == name).State;

        public void Dispose() => _provider.Dispose();
    }
}
