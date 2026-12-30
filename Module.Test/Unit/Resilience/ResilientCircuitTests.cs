using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Module.Application.Common;
using Module.Infrastructure.Media;
using Module.Infrastructure.Resilience;
using System.Diagnostics;

namespace Module.Test.Unit.Resilience;

public class ResilientCircuitTests
{
    private static readonly CircuitBreakerSettings Settings = new()
    {
        TimeoutMs = 8000,
        UploadTimeoutMs = 90000,
        ErrorThresholdPercentage = 50,
        VolumeThreshold = 2,
        SamplingDurationMs = 10_000,
        ResetTimeoutMs = 30_000
    };

    [Fact]
    [Trait("Category", "positive")]
    public async Task A_successful_call_returns_its_result_and_is_counted()
    {
        var circuit = CreateCircuit();

        var result = await circuit.ExecuteAsync<int>(_ => Task.FromResult(42), default);

        Assert.Equal(42, result);
        var snapshot = circuit.GetSnapshot();
        Assert.Equal("closed", snapshot.State);
        Assert.Equal(1, snapshot.Stats.Successes);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Server_failures_open_the_circuit_and_the_next_call_fails_fast_with_503()
    {
        var circuit = CreateCircuit();
        var invocations = 0;
        Task<int> Failing(CancellationToken _)
        {
            invocations++;
            throw new InvalidOperationException("Cloudinary respondió 500");
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => circuit.ExecuteAsync<int>(Failing, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => circuit.ExecuteAsync<int>(Failing, default));
        var rejected = await Assert.ThrowsAsync<AppException>(() => circuit.ExecuteAsync<int>(Failing, default));

        Assert.Equal(503, rejected.StatusCode);
        Assert.Equal(2, invocations);
        var snapshot = circuit.GetSnapshot();
        Assert.Equal("open", snapshot.State);
        Assert.Equal(2, snapshot.Stats.Failures);
        Assert.Equal(1, snapshot.Stats.Rejects);
    }

    [Fact]
    [Trait("Category", "boundary")]
    public async Task Client_errors_do_not_open_the_circuit()
    {
        var circuit = CreateCircuit();

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var error = await Assert.ThrowsAsync<AppException>(() =>
                circuit.ExecuteAsync<int>(_ => throw AppException.BadRequest("Archivo inválido."), default));
            Assert.Equal(400, error.StatusCode);
        }

        Assert.Equal("closed", circuit.GetSnapshot().State);
        Assert.Equal(0, circuit.GetSnapshot().Stats.Failures);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task A_call_that_ignores_the_token_is_still_cut_by_the_timeout_when_wrapped_with_WaitAsync()
    {
        var circuit = CreateCircuit(TimeSpan.FromMilliseconds(100));
        var stopwatch = Stopwatch.StartNew();

        var error = await Assert.ThrowsAsync<AppException>(() =>
            circuit.ExecuteAsync(token => Task.Delay(TimeSpan.FromSeconds(30)).WaitAsync(token), default));

        Assert.Equal(503, error.StatusCode);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5));
        Assert.Equal(1, circuit.GetSnapshot().Stats.Timeouts);
    }

    [Fact]
    [Trait("Category", "boundary")]
    public async Task A_request_cancelled_by_the_user_is_not_a_failure()
    {
        var circuit = CreateCircuit();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            circuit.ExecuteAsync(token => Task.Delay(TimeSpan.FromSeconds(30), token), cancelled.Token));

        Assert.Equal(0, circuit.GetSnapshot().Stats.Failures);
    }

    [Fact]
    [Trait("Category", "positive")]
    public void Cloudinary_registers_each_circuit_once_with_its_own_timeout()
    {
        var registry = CreateRegistry();

        CloudinaryCircuits.Register(registry, Settings);

        Assert.Equal(TimeSpan.FromMilliseconds(Settings.UploadTimeoutMs), registry.Get(CloudinaryCircuits.Upload).Timeout);
        Assert.Equal(TimeSpan.FromMilliseconds(Settings.TimeoutMs), registry.Get(CloudinaryCircuits.Destroy).Timeout);
        Assert.Equal(new[] { CloudinaryCircuits.Destroy, CloudinaryCircuits.Upload }, registry.GetStatus().Select(s => s.Name));
    }

    [Fact]
    [Trait("Category", "negative")]
    public void The_registry_rejects_unknown_and_duplicated_circuits()
    {
        var registry = CreateRegistry();
        registry.Add("payments", TimeSpan.FromSeconds(5));

        Assert.Throws<InvalidOperationException>(() => registry.Get("unknown"));
        Assert.Throws<InvalidOperationException>(() => registry.Add("payments", TimeSpan.FromSeconds(5)));
    }

    private static ResilientCircuit CreateCircuit(TimeSpan? timeout = null) =>
        new("test", Settings, timeout ?? TimeSpan.FromSeconds(5), NullLogger.Instance);

    private static CircuitBreakerRegistry CreateRegistry() =>
        new(Options.Create(Settings), NullLoggerFactory.Instance);
}
