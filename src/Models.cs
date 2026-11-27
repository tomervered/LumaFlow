namespace LumaFlow;

public record SensorReading(string Id, string Name, string Hardware, string HardwareType, string Type, float? Value, float? Min, float? Max);
public record FanReading(string Id, string Name, string Hardware, float? Value, float Minimum, float Maximum, FanRule? Rule, string? RpmSensor = null, float? Rpm = null, string Role = "unknown", bool Connected = false, bool FeedbackConfirmed = false);
public record CurvePoint(float Temperature, float Speed);
public record FanRule(string Mode, string Source, float Speed, CurvePoint[] Points, float Minimum = 0, float Critical = 85, float TargetRpm = 1000, string? RpmSensor = null);
public record Lighting(string Effect = "rainbow", string Color = "#7c6cff", float Brightness = 60, float Speed = 40, int[]? Devices = null, bool Enabled = false);
