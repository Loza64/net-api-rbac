namespace Module.Infrastructure.Resilience;

internal sealed class CircuitCounters
{
    private long _calls, _successes, _failures, _rejections, _timeouts, _totalLatencyMs, _measuredCalls;

    public void RecordCall() => Interlocked.Increment(ref _calls);

    public void RecordSuccess() => Interlocked.Increment(ref _successes);

    public void RecordFailure() => Interlocked.Increment(ref _failures);

    public void RecordRejection() => Interlocked.Increment(ref _rejections);

    public void RecordTimeout()
    {
        Interlocked.Increment(ref _timeouts);
        Interlocked.Increment(ref _failures);
    }

    public void RecordLatency(TimeSpan elapsed)
    {
        Interlocked.Add(ref _totalLatencyMs, (long)elapsed.TotalMilliseconds);
        Interlocked.Increment(ref _measuredCalls);
    }

    public CircuitBreakerStats ToStats()
    {
        var measured = Interlocked.Read(ref _measuredCalls);
        var meanLatencyMs = measured == 0 ? 0 : Math.Round(Interlocked.Read(ref _totalLatencyMs) / (double)measured, 2);

        return new CircuitBreakerStats(
            Fires: Interlocked.Read(ref _calls),
            Successes: Interlocked.Read(ref _successes),
            Failures: Interlocked.Read(ref _failures),
            Rejects: Interlocked.Read(ref _rejections),
            Timeouts: Interlocked.Read(ref _timeouts),
            LatencyMeanMs: meanLatencyMs);
    }
}
