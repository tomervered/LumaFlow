namespace LumaFlow;

public static class SensorIdentity
{
    public static string? Controller(string id)
    {
        var sensor = id.LastIndexOf('/');
        if (sensor <= 0)
            return null;
        var category = id.LastIndexOf('/', sensor - 1);
        return category > 0 ? id[..category] : null;
    }

    public static bool SameController(string a, string b) => Controller(a) is string key && key == Controller(b);
}
