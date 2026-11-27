using LibreHardwareMonitor.Hardware;
using System.Security.Principal;
using LumaFlow.Runtime;

namespace LumaFlow;

/// <summary>Serializes hardware access, refreshes telemetry and schedules the fan controller.</summary>
public sealed class HardwareService : BackgroundService
{
    private readonly Computer computer = new() { IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true, IsMemoryEnabled = true, IsStorageEnabled = true, IsControllerEnabled = true };
    private readonly object gate = new();
    private readonly object temperatureGate = new();
    private readonly FanControlService cooling;
    private readonly Queue<HistoryPoint> history = new();
    private SensorReading[] sensors = [];
    private readonly RuntimeDemand demand;
    private long sampledAt;

    public HardwareService(Settings settings, RuntimeDemand? demand = null)
    {
        this.demand = demand ?? new();
        cooling = new(settings, Temperature);
    }
    public void TouchViewer() => demand.TouchViewer();
    public void RequireLightingTemperature(bool value) => demand.ThermalLighting = value;
    public bool IsDormant
    {
        get
        {
            lock (gate)
                return !cooling.HasActiveRules && !demand.HasViewer && !demand.ThermalLighting;
        }
    }
    public readonly bool IsAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    public string Status { get; private set; } = "Detecting hardware";
    public DateTimeOffset? Updated
    {
        get; private set;
    }
    public SensorReading[] Sensors
    {
        get
        {
            lock (gate)
                return sensors;
        }
    }
    public HistoryPoint[] History
    {
        get
        {
            lock (gate)
                return history.ToArray();
        }
    }
    public SensorReading? GpuCore
    {
        get
        {
            lock (gate)
                return Fresh ? ThermalHistory.GpuCore(sensors) : null;
        }
    }
    public FanReading[] Fans
    {
        get
        {
            lock (gate)
                return cooling.Readings(sensors);
        }
    }
    private bool Fresh => Updated is not null && DateTimeOffset.UtcNow - Updated <= TimeSpan.FromSeconds(5);

    public HardwareSnapshot Snapshot(string? view, bool expanded)
    {
        demand.TouchViewer();
        lock (gate)
        {
            var gpu = Fresh ? ThermalHistory.GpuCore(sensors) : null;
            return new(Updated, Status, DashboardSensors(view, expanded), cooling.Readings(sensors),
                view is null or "overview" ? ChartSensors : [], Temperature("cpu"), gpu, TelemetrySummary.Read(sensors, gpu));
        }
    }

    public object[] ChartSensors => Sensors.Where(s => ThermalHistory.Group(s) is "ram" or "ssd" or "vrm" or "board")
        .Select(s => (object)new { id = s.Id, label = s.Name, hardware = s.Hardware, group = ThermalHistory.Group(s), value = s.Value }).ToArray();

    public static SensorReading? MatchFeedback(string id, string? requested, SensorReading[] readings) => FanFeedback.Suggest(id, requested, readings);
    public void SetRole(string id, string role)
    {
        lock (gate)
            cooling.SetRole(id, role);
    }
    public void ConfirmFeedback(string id, string sensor)
    {
        lock (gate)
            cooling.ConfirmFeedback(id, sensor, sensors);
    }

    public SensorReading[] DashboardSensors(string? view, bool expanded)
    {
        var all = Sensors;
        if (view is not ("overview" or "lighting" or "cooling") || expanded)
            return all;
        return all.Where(s => s.Type == "Fan" ||
            s.Type == "Load" && (s.Name.Contains("total", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("core", StringComparison.OrdinalIgnoreCase) || s.HardwareType == "Memory") ||
            view == "overview" && s.Type == "Data" && s.HardwareType == "Memory" && s.Name is "Memory Used" or "Memory Available" ||
            s.Type == "Temperature" && (view == "cooling" || s.HardwareType == "Cpu" || s.HardwareType.StartsWith("Gpu"))).ToArray();
    }

    public float? Temperature(string source = "max")
    {
        lock (temperatureGate)
        {
            if (Updated is null || (sampledAt != 0 && System.Diagnostics.Stopwatch.GetElapsedTime(Interlocked.Read(ref sampledAt)) > TimeSpan.FromSeconds(5)))
                return null;
            var available = sensors.Where(s => ThermalHistory.IsMeasurement(s) && s.Value is > 0 and <= 150);
            if (source == "max" && sensors.Any(s => s.HardwareType == "Cpu") && !available.Any(s => s.HardwareType == "Cpu"))
                return null;
            available = source switch
            {
                "cpu" => available.Where(s => s.HardwareType == "Cpu"),
                "gpu" => available.Where(s => s.HardwareType.StartsWith("Gpu")),
                "max" => available.Where(s => s.HardwareType == "Cpu" || s.HardwareType.StartsWith("Gpu")),
                _ => available.Where(s => s.Id == source)
            };
            return available.Select(s => s.Value).DefaultIfEmpty(null).Max();
        }
    }

    public FanRule Apply(string id, FanRule rule)
    {
        Curve.Validate(rule);
        lock (gate)
        {
            if (rule.Mode != "auto" && System.Diagnostics.Process.GetProcessesByName("FanControl").Length > 0)
                throw new ArgumentException("Exit FanControl before enabling LumaFlow fan control.");
            var applied = cooling.Apply(id, rule, sensors, IsAdmin);
            demand.Wake();
            return applied;
        }
    }

    public void ReleaseAll()
    {
        lock (gate)
            cooling.ReleaseAll();
        demand.Wake();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            computer.Open();
            while (!stoppingToken.IsCancellationRequested)
            {
                var cycleStarted = DateTime.UtcNow;
                lock (gate)
                {
                    try
                    {
                        var readings = new List<SensorReading>();
                        var available = new List<IFanActuator>();
                        foreach (var hw in computer.Hardware)
                            Read(hw, readings, available);
                        lock (temperatureGate)
                        {
                            sensors = readings.ToArray();
                            Updated = DateTimeOffset.UtcNow;
                            Interlocked.Exchange(ref sampledAt, System.Diagnostics.Stopwatch.GetTimestamp());
                        }
                        cooling.Discover(available);
                        cooling.Tick(sensors);
                        history.Enqueue(ThermalHistory.Capture(Updated, sensors));
                        while (history.Count > 600 || history.Count > 0 && history.Peek().Time < Updated.Value.AddMinutes(-10))
                            history.Dequeue();
                        Status = cooling.Error ?? (IsAdmin ? "Live hardware readings" : "Limited access; administrator access may be needed for motherboard sensors");
                    }
                    catch (Exception ex)
                    {
                        lock (temperatureGate)
                            Updated = null;
                        Status = "Sensor update failed: " + ex.Message;
                        cooling.FailSafe();
                    }
                }
                TimeSpan interval;
                lock (gate)
                    interval = demand.SensorInterval(cooling.HasActiveRules);
                // Viewer heartbeats do not turn one sample/second into request-rate polling.
                var due = cycleStarted + interval;
                while (DateTime.UtcNow < due)
                {
                    var remaining = due - DateTime.UtcNow;
                    if (remaining <= TimeSpan.Zero)
                        break;
                    await demand.Wait(remaining, stoppingToken);
                    lock (gate)
                        if (demand.SensorInterval(cooling.HasActiveRules) < interval)
                            break;
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        catch (Exception ex) { Status = "Hardware unavailable: " + ex.Message; }
        finally { ReleaseAll(); computer.Close(); }
    }

    private static void Read(IHardware hardware, List<SensorReading> readings, List<IFanActuator> controls)
    {
        hardware.Update();
        foreach (var sensor in hardware.Sensors)
        {
            float? Clean(float? value) => value.HasValue && float.IsFinite(value.Value) && (sensor.SensorType != SensorType.Temperature || value is > 0 and <= 150) ? value : null;
            readings.Add(new(sensor.Identifier.ToString(), sensor.Name, hardware.Name, hardware.HardwareType.ToString(), sensor.SensorType.ToString(), Clean(sensor.Value), Clean(sensor.Min), Clean(sensor.Max)));
            if (sensor.Control is not null && sensor.SensorType == SensorType.Control)
                controls.Add(new SensorFanActuator(sensor));
        }
        foreach (var child in hardware.SubHardware)
            Read(child, readings, controls);
    }
}

public record HistoryPoint(DateTimeOffset? Time, float? Cpu, float? Gpu, float? Vram = null, float? Hotspot = null, Dictionary<string, float?>? Components = null);
public record HardwareSnapshot(DateTimeOffset? Updated, string Status, SensorReading[] Sensors, FanReading[] Fans,
    object[] ChartSensors, float? Cpu, SensorReading? Gpu, UtilizationReading Utilization);
