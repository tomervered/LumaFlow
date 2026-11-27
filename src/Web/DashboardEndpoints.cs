using LumaFlow.Configuration;

namespace LumaFlow.Web;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this WebApplication app)
    {
        app.MapGet("/health", (AppOptions options) => new { app = "LumaFlow", port = options.Port, version = AppOptions.Version, rgbBackend = "native-usb-hid", effectsEngine = "mapped-fields", diagnosticsOnly = options.DiagnosticsOnly, desktop = !Environment.GetCommandLineArgs().Contains("--headless") && (!options.DiagnosticsOnly || Environment.GetCommandLineArgs().Contains("--desktop-preview")) });
        app.MapGet("/api/state", (string? view, bool? sensors, HardwareService hw, LightingService rgb, Settings settings) =>
        {
            var snapshot = hw.Snapshot(view, sensors == true);
            var gpu = snapshot.Gpu;
            return new
            {
                machine = Environment.MachineName,
                port = settings.Port,
                isAdmin = hw.IsAdmin,
                status = string.IsNullOrEmpty(settings.RecoveryWarning) ? snapshot.Status : settings.RecoveryWarning,
                updated = snapshot.Updated,
                sensors = snapshot.Sensors,
                temperatureSources = snapshot.Sensors.Where(s => ThermalHistory.IsMeasurement(s) && s.Value is not null).ToArray(),
                fans = snapshot.Fans,
                chartSensors = snapshot.ChartSensors,
                temperatures = new
                {
                    cpu = snapshot.Cpu,
                    gpu = gpu?.Value,
                    gpuHardware = gpu?.Hardware
                },
                utilization = snapshot.Utilization,
                lighting = rgb.Current,
                rgb = new
                {
                    backend = "native-usb-hid",
                    connected = rgb.Connected,
                    status = rgb.Status,
                    errors = rgb.Errors,
                    capture = rgb.CaptureStatus,
                    devices = rgb.Devices,
                    frames = rgb.Frames,
                    ledOverrides = rgb.Overrides
                },
                presets = settings.FanPresets,
                vrmSensor = settings.VrmSensor
            };
        });
        app.MapGet("/api/history", (DateTimeOffset? since, HardwareService hw) => since is null ? hw.History : hw.History.Where(p => p.Time > since).ToArray());
        app.MapPost("/api/sensors/vrm", (VrmSelection request, HardwareService hw, Settings settings) =>
        {
            if (request.Id is not null && !hw.Sensors.Any(s => s.Id == request.Id && ThermalHistory.Group(s) is "board" or "vrm"))
                throw new ArgumentException("Choose an available motherboard temperature sensor.");
            lock (settings)
            {
                settings.VrmSensor = request.Id;
                settings.Save();
            }
            return Results.Ok(new
            {
                ok = true
            });
        });
    }
}

public record VrmSelection(string? Id);
