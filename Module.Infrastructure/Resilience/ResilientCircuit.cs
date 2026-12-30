using Microsoft.Extensions.Logging;
using Module.Application.Common;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;
using System.Diagnostics;

namespace Module.Infrastructure.Resilience;

public sealed class ResilientCircuit
{
    private const string UnavailableMessage =
        "El servicio de almacenamiento de archivos no está disponible en este momento. Intenta de nuevo en unos segundos.";

    private readonly ResiliencePipeline _pipeline;
    private readonly CircuitBreakerStateProvider _state = new();
    private readonly CircuitCounters _counters = new();
    private readonly ILogger _logger;

    public ResilientCircuit(string name, CircuitBreakerSettings settings, TimeSpan timeout, ILogger logger)
    {
        Name = name;
        Timeout = timeout;
        _logger = logger;

        _pipeline = new ResiliencePipelineBuilder()
            .AddCircuitBreaker(CreateBreakerOptions(settings))
            .AddTimeout(CreateTimeoutOptions(timeout))
            .Build();
    }

    public string Name { get; }

    public TimeSpan Timeout { get; }

    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        _counters.RecordCall();
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = await _pipeline.ExecuteAsync(async token => await action(token), ct);
            _counters.RecordSuccess();
            return result;
        }
        catch (BrokenCircuitException)
        {
            _counters.RecordRejection();
            _logger.LogWarning("[{Circuit}] llamada rechazada: el circuito está abierto", Name);
            throw Unavailable();
        }
        catch (TimeoutRejectedException)
        {
            _counters.RecordTimeout();
            throw Unavailable();
        }
        catch (Exception ex) when (CountsAsFailure(ex))
        {
            _counters.RecordFailure();
            _logger.LogError(ex, "[{Circuit}] llamada fallida", Name);
            throw;
        }
        finally
        {
            _counters.RecordLatency(Stopwatch.GetElapsedTime(started));
        }
    }

    public Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken ct) =>
        ExecuteAsync(async token =>
        {
            await action(token);
            return true;
        }, ct);

    public CircuitBreakerSnapshot GetSnapshot() =>
        new(Name, StateName(_state.CircuitState), _state.CircuitState != CircuitState.Isolated, _counters.ToStats());

    private CircuitBreakerStrategyOptions CreateBreakerOptions(CircuitBreakerSettings settings) => new()
    {
        FailureRatio = settings.ErrorThresholdPercentage / 100d,
        MinimumThroughput = settings.VolumeThreshold,
        SamplingDuration = TimeSpan.FromMilliseconds(settings.SamplingDurationMs),
        BreakDuration = TimeSpan.FromMilliseconds(settings.ResetTimeoutMs),
        StateProvider = _state,
        ShouldHandle = args => ValueTask.FromResult(CountsAsFailure(args.Outcome.Exception)),
        OnOpened = _ =>
        {
            _logger.LogWarning("[{Circuit}] OPEN: se cortan las llamadas", Name);
            return default;
        },
        OnHalfOpened = _ =>
        {
            _logger.LogInformation("[{Circuit}] HALF-OPEN: se prueba con la siguiente llamada", Name);
            return default;
        },
        OnClosed = _ =>
        {
            _logger.LogInformation("[{Circuit}] CLOSED: llamadas normales de nuevo", Name);
            return default;
        }
    };

    private TimeoutStrategyOptions CreateTimeoutOptions(TimeSpan timeout) => new()
    {
        Timeout = timeout,
        OnTimeout = args =>
        {
            _logger.LogWarning("[{Circuit}] la llamada superó el timeout de {Timeout}", Name, args.Timeout);
            return default;
        }
    };

    private static bool CountsAsFailure(Exception? exception) => exception switch
    {
        null => false,
        OperationCanceledException => false,
        AppException { StatusCode: < 500 } => false,
        _ => true
    };

    private static string StateName(CircuitState state) => state switch
    {
        CircuitState.Open or CircuitState.Isolated => "open",
        CircuitState.HalfOpen => "halfOpen",
        _ => "closed"
    };

    private static AppException Unavailable() => new(503, "Servicio no disponible", UnavailableMessage);
}
