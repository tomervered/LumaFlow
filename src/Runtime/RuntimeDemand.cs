namespace LumaFlow.Runtime;

/// <summary>Visible clients request fresh telemetry; hardware control always overrides idle pacing.</summary>
public sealed class RuntimeDemand(TimeProvider? time = null)
{
    private readonly TimeProvider clock = time ?? TimeProvider.System;
    private readonly SemaphoreSlim changed = new(0, 1);
    private long lastViewer = long.MinValue;
    private int thermalLighting;
    public bool HasViewer => Interlocked.Read(ref lastViewer) is var stamp && stamp != long.MinValue && clock.GetElapsedTime(stamp) < TimeSpan.FromSeconds(12);
    public bool ThermalLighting
    {
        get => Volatile.Read(ref thermalLighting) != 0; set
        {
            if (Interlocked.Exchange(ref thermalLighting, value ? 1 : 0) != (value ? 1 : 0))
                Wake();
        }
    }
    public void TouchViewer()
    {
        Interlocked.Exchange(ref lastViewer, clock.GetTimestamp());
        Wake();
    }
    public TimeSpan SensorInterval(bool activeFans) => TimeSpan.FromSeconds(activeFans || ThermalLighting || HasViewer ? 1 : 15);
    public void Wake()
    {
        try
        {
            changed.Release();
        }
        catch (SemaphoreFullException) { }
    }
    public Task<bool> Wait(TimeSpan duration, CancellationToken token) => changed.WaitAsync(duration, token);
}
