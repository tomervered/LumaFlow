using System.Text.RegularExpressions;
namespace LumaFlow;

public static class ThermalHistory
{
    private static readonly Regex Metadata = new("limit|resolution|warning|critical|threshold", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Vrm = new(@"\b(vrm|mos|vcore)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static bool IsMeasurement(SensorReading sensor) => sensor.Type == "Temperature" && !Metadata.IsMatch(sensor.Name);
    public static string? Group(SensorReading s)
    {
        if (!IsMeasurement(s))
            return null;
        if (s.HardwareType == "Memory")
            return "ram";
        if (s.HardwareType == "Storage")
            return "ssd";
        if (s.HardwareType == "Cpu")
            return "cpu";
        if (s.HardwareType.StartsWith("Gpu"))
        {
            if (s.Name.Contains("hot", StringComparison.OrdinalIgnoreCase))
                return "hotspot";
            if (s.Name.Contains("memory", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("vram", StringComparison.OrdinalIgnoreCase))
                return "vram";
            if (s.Name.Contains("core", StringComparison.OrdinalIgnoreCase) || s.Name.Equals("GPU", StringComparison.OrdinalIgnoreCase) || s.Name.Equals("GPU Temperature", StringComparison.OrdinalIgnoreCase))
                return "gpu";
            return null;
        }
        if (s.HardwareType is "SuperIO" or "Motherboard" or "EmbeddedController")
            return Vrm.IsMatch(s.Name) ? "vrm" : "board";
        return null;
    }
    public static float? Maximum(IEnumerable<SensorReading> sensors) => sensors.Select(s => s.Value).Where(v => v is > 0 and <= 150).DefaultIfEmpty(null).Max();
    public static SensorReading? GpuCore(IEnumerable<SensorReading> sensors) => sensors.Where(s => Group(s) == "gpu" && s.Value is > 0 and <= 150).OrderByDescending(s => s.Value).FirstOrDefault();
    public static HistoryPoint Capture(DateTimeOffset? time, SensorReading[] sensors)
    {
        var groups = sensors.Select(s => (Sensor: s, Group: Group(s))).Where(x => x.Group is not null).ToArray();
        var gpu = GpuCore(sensors);
        float? Read(string group) => Maximum(groups.Where(x => x.Group == group && (group is not ("gpu" or "vram" or "hotspot") || gpu is not null && SensorIdentity.SameController(x.Sensor.Id, gpu.Id))).Select(x => x.Sensor));
        return new(time, Read("cpu"), gpu?.Value, Read("vram"), Read("hotspot"), groups.Where(x => x.Group is "ram" or "ssd" or "vrm" or "board").ToDictionary(x => x.Sensor.Id, x => x.Sensor.Value));
    }
}
