using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Module.Application.Common;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Module.Infrastructure.Resilience;

public sealed record CircuitBreakerStats(
    long Fires, long Successes, long Failures, long Rejects, long Timeouts, double LatencyMeanMs);

public sealed record CircuitBreakerSnapshot(string Name, string State, bool Enabled, CircuitBreakerStats Stats);

public sealed class ResilientCircuit
{
    private const string UnavailableMessage =
        "El servicio de almacenamiento de archivos no está disponible en este momento. Intenta de nuevo en unos segundos.";

    private readonly ResiliencePipeline _pipeline;
    private readonly CircuitBreakerStateProvider _state = new();
    private readonly ILogger _logger;
    private long _fires, _successes, _failures, _rejects, _timeouts, _latencyTotalMs, _latencyCount;

    public string Name { get; }

    public ResilientCircuit(string name, CircuitBreakerSettings settings, ILogger logger)
    {
        Name = name;
        _logger = logger;

        _pipeline = new ResiliencePipelineBuilder()
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio = settings.ErrorThresholdPercentage / 100d,
                MinimumThroughput = settings.VolumeThreshold,
                SamplingDuration = TimeSpan.FromMilliseconds(settings.SamplingDurationMs),
                BreakDuration = TimeSpan.FromMilliseconds(settings.ResetTimeoutMs),
                StateProvider = _state,
                ShouldHandle = args => ValueTask.FromResult(IsFailure(args.Outcome.Exception)),
                OnOpened = _ =>
                {
                    _logger.LogWarning("[{Breaker}] OPEN: cortando llamadas", Name);
                    return default;
                },
                OnHalfOpened = _ =>
                {
                    _logger.LogInformation("[{Breaker}] HALF-OPEN: probando con la siguiente llamada", Name);
                    return default;
                },
                OnClosed = _ =>
                {
                    _logger.LogInformation("[{Breaker}] CLOSED: llamadas normales de nuevo", Name);
                    return default;
                }
            })
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromMilliseconds(settings.TimeoutMs),
                OnTimeout = args =>
                {
                    _logger.LogWarning("[{Breaker}] la llamada superó el timeout ({Timeout})", Name, args.Timeout);
                    return default;
                }
            })
            .Build();
    }

    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        Interlocked.Increment(ref _fires);
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = await _pipeline.ExecuteAsync(async token => await action(token), ct);
            Interlocked.Increment(ref _successes);
            return result;
        }
        catch (BrokenCircuitException ex)
        {
            Interlocked.Increment(ref _rejects);
            _logger.LogWarning("[{Breaker}] llamada rechazada, circuito abierto: {Message}", Name, ex.Message);
            throw Unavailable();
        }
        catch (TimeoutRejectedException)
        {
            Interlocked.Increment(ref _timeouts);
            Interlocked.Increment(ref _failures);
            throw Unavailable();
        }
        catch (Exception ex) when (IsFailure(ex))
        {
            Interlocked.Increment(ref _failures);
            _logger.LogError(ex, "[{Breaker}] llamada fallida", Name);
            throw;
        }
        finally
        {
            Interlocked.Add(ref _latencyTotalMs, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            Interlocked.Increment(ref _latencyCount);
        }
    }

    public CircuitBreakerSnapshot GetSnapshot()
    {
        var count = Interlocked.Read(ref _latencyCount);
        var state = _state.CircuitState switch
        {
            CircuitState.Open or CircuitState.Isolated => "open",
            CircuitState.HalfOpen => "halfOpen",
            _ => "closed"
        };
        return new CircuitBreakerSnapshot(Name, state, _state.CircuitState != CircuitState.Isolated,
            new CircuitBreakerStats(
                Interlocked.Read(ref _fires),
                Interlocked.Read(ref _successes),
                Interlocked.Read(ref _failures),
                Interlocked.Read(ref _rejects),
                Interlocked.Read(ref _timeouts),
                count == 0 ? 0 : Math.Round(Interlocked.Read(ref _latencyTotalMs) / (double)count, 2)));
    }

    private static bool IsFailure(Exception? ex) => ex switch
    {
        null => false,
        OperationCanceledException => false,
        AppException app when app.StatusCode < 500 => false,
        _ => true
    };

    private static AppException Unavailable() => new(503, "Servicio no disponible", UnavailableMessage);
}
