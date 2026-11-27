namespace LumaFlow;

public static class FanFeedback
{
    public static SensorReading? Suggest(string id, string? requested, SensorReading[] readings)
    {
        var separator = id.LastIndexOf("/control/", StringComparison.Ordinal);
        if (separator < 0)
            return null;
        var candidate = id[..separator] + "/fan/" + id[(separator + 9)..];
        if (requested is not null && requested != candidate)
            return null;
        return readings.FirstOrDefault(s => s.Type == "Fan" && s.Id == candidate);
    }

    public static SensorReading? Confirmed(string id, string sensor, SensorReading[] readings) =>
        readings.FirstOrDefault(s => s.Type == "Fan" && s.Id == sensor && SensorIdentity.SameController(id, s.Id));
}
