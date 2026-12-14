namespace Anthro.Core;

public sealed partial class Campaign
{

    public bool MeasureTurns { get; set; }

    public Dictionary<string, (double Milliseconds, long Bytes)> LastTurnMetrics { get; } = [];

    private (long Time, long Bytes) TurnMetricStart() => MeasureTurns ? (System.Diagnostics.Stopwatch.GetTimestamp(), GC.GetAllocatedBytesForCurrentThread()) : default;

    private void TurnMetric(string name, (long Time, long Bytes) start)
    {
        if (!MeasureTurns)
            return;
        var prior = LastTurnMetrics.GetValueOrDefault(name);
        LastTurnMetrics[name] = (prior.Milliseconds + System.Diagnostics.Stopwatch.GetElapsedTime(start.Time).TotalMilliseconds, prior.Bytes + GC.GetAllocatedBytesForCurrentThread() - start.Bytes);
    }
}
