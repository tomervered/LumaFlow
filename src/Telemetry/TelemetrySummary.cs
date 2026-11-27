namespace LumaFlow;

public static class TelemetrySummary
{
    public static UtilizationReading Read(SensorReading[] sensors, SensorReading? gpu)
    {
        float? Load(string type) => sensors.FirstOrDefault(s => s.Type == "Load" && s.HardwareType == type && (s.Name.Contains("total", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("core", StringComparison.OrdinalIgnoreCase)))?.Value;
        var gpuLoad = gpu is null ? null : sensors.FirstOrDefault(s => s.Type == "Load" && SensorIdentity.SameController(gpu.Id, s.Id) && s.Name.Contains("core", StringComparison.OrdinalIgnoreCase))?.Value;
        var memory = sensors.Where(s => s.HardwareType == "Memory" && s.Type == "Data" && !s.Hardware.Contains("virtual", StringComparison.OrdinalIgnoreCase)).ToArray();
        var used = memory.FirstOrDefault(s => s.Name == "Memory Used")?.Value;
        var available = memory.FirstOrDefault(s => s.Name == "Memory Available")?.Value;
        var disk = sensors.Where(s => s.HardwareType == "Storage" && s.Type == "Load" && s.Name.Equals("Total Activity", StringComparison.OrdinalIgnoreCase)).Select(s => s.Value).DefaultIfEmpty(null).Max();
        return new(Load("Cpu"), gpuLoad, used, used is null || available is null ? null : used + available, disk);
    }
}

public sealed record UtilizationReading(float? CpuLoad, float? GpuLoad, float? RamUsed, float? RamTotal, float? DiskLoad);
